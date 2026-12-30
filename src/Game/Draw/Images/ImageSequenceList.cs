// Translated from ImageLib.pas.
using System.Collections;
using System.Diagnostics.CodeAnalysis;
using Aow.Engine.Collections;
using Aow.Formats.Tree;

namespace Aow.Game.Draw.Images;

// the image sequences of the indices, each the first layer of a chain (nil for none). FLinked
// (the sequences are linked to their libraries), FILManager, FImageLibrary (the library of the
// sequences without a library name)
public sealed class ImageSequenceList(ImageLibraryManager? imageLibraryManager, CustomImageLibrary? imageLibrary) : IReadOnlyList<ImageSequence?>
{
    private readonly List<ImageSequence?> _items = [];

    public int Count => _items.Count;

    public ImageSequence? this[int index]
    {
        get => _items[index];
        set => _items[index] = value;
    }

    public void Add(ImageSequence? sequence) => _items.Add(sequence);

    public void RemoveAt(int index) => _items.RemoveAt(index);

    public void Clear() => _items.Clear();

    public IEnumerator<ImageSequence?> GetEnumerator() => _items.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    // { HSEngine's TMapObjectResource.MsgProc writes FILManager directly }

    // ImageLib.pas:8939
    public ImageSequence? GetLayerImageSequence(int index, int layer)
    {
        ImageSequence? result = index < Count ? _items[index] : null;
        while (result is not null && layer != result.Layer)
        {
            result = result.Next;
        }

        return result;
    }

    // ImageLib.pas:8949
    // { Deletes the empty indices at the end; returns the last index with a sequence }
    public int ReduceCount()
    {
        int result = Count - 1;
        while (result >= 0 && _items[result] is null)
        {
            RemoveAt(result);
            result -= 1;
        }

        return result;
    }

    /// <summary>
    /// The entries <c>TImageSequenceList.SaveToStream</c> (ImageLib.pas:8986) writes, after the same
    /// <see cref="ReduceCount"/>.
    /// </summary>
    internal List<IReadOnlyList<SequenceLayer>?> SaveLayers()
    {
        _ = ReduceCount();
        List<IReadOnlyList<SequenceLayer>?> entries = [with(Count)];
        for (int i = 0, last = Count - 1; i <= last; i++)
        {
            entries.Add(_items[i]?.SaveLayers());
        }

        return entries;
    }

    /// <summary>
    /// <c>TImageSequenceList.LoadFromStream</c> (ImageLib.pas:8959) from stored entries: the chains
    /// are built in entry and layer order, and each frame-table layer draws its image index from
    /// <c>Random</c> where the stream load draws it.
    /// </summary>
    internal void LoadLayers(IReadOnlyList<IReadOnlyList<SequenceLayer>?> entries)
    {
        Clear();
        foreach (IReadOnlyList<SequenceLayer>? layers in entries)
        {
            if (layers is not null)
            {
                ImageSequence sequence = new(this);
                sequence.LoadLayers(layers, index: 0);
                Add(sequence);
            }
            else
            {
                Add(null);
            }
        }

        if (Linked)
        {
            Linked = false;
            LinkToImageLibrary();
        }
    }

    // ImageLib.pas:9052
    public void SetImageSequence(int index, ImageSequence? sequence)
    {
        while (index >= Count)
        {
            Add(null);
        }

        _items[index] = sequence;
    }

    // ImageLib.pas:9059
    public int GetSubCount(int index)
    {
        int result = 0;
        ImageSequence? sequence = index < Count ? _items[index] : null;

        while (sequence is not null)
        {
            sequence = sequence.Next;
            result += 1;
        }

        return result;
    }

    // ImageLib.pas:9076
    // { Original bug: a Sequence that is not in the chain runs past its end (nil dereference). }
    public int IndexOfSub(int index, ImageSequence sequence)
    {
        int result = 0;
        ImageSequence? currentSequence = index < Count ? _items[index] : null;

        while (currentSequence != sequence)
        {
            // The end of the chain fails here, the original bug that the comment above names.
            currentSequence = currentSequence!.Next;
            result += 1;
        }

        return currentSequence is null ? -1 : result;
    }

    // ImageLib.pas:9093
    public ImageSequence? GetSubImageSequence(int index, int subIndex)
    {
        int position = 0;
        ImageSequence? result = index < Count ? _items[index] : null;

        while (result is not null && position != subIndex)
        {
            result = result.Next;
            position += 1;
        }

        return result;
    }

    // ImageLib.pas:9111
    // { Inserts Sequence into the chain of Index by its layer. Original bug: an existing layer is
    //   only detected after the first link, not at the head of the chain. }
    public void Add(int index, ImageSequence sequence)
    {
        ImageSequence? currentSequence = index < Count ? _items[index] : null;

        if (currentSequence is not null)
        {
            ImageSequence? previous = null;
            while (currentSequence is not null && currentSequence.Layer < sequence.Layer)
            {
                previous = currentSequence;
                currentSequence = currentSequence.Next;
            }

            if (previous is not null)
            {
                if (currentSequence is not null && sequence.Layer == currentSequence.Layer)
                {
                    throw new InvalidOperationException("Layer does already exist");
                }

                previous.Next = sequence;
                sequence.Next = currentSequence;
            }
            else
            {
                _items[index] = sequence;
                sequence.Next = currentSequence;
            }
        }
        else
        {
            SetImageSequence(index, sequence: sequence);
        }
    }

    // ImageLib.pas:9145
    // { Takes Sequence out of the chain of Index (it is not freed) }
    public void Delete(int index, ImageSequence sequence)
    {
        if (index < Count)
        {
            ImageSequence? previous = null;
            ImageSequence? currentSequence = _items[index];
            while (currentSequence is not null && currentSequence != sequence)
            {
                previous = currentSequence;
                currentSequence = currentSequence.Next;
            }

            if (currentSequence is not null && currentSequence == sequence)
            {
                if (previous is not null)
                {
                    previous.Next = currentSequence.Next;
                }
                else
                {
                    _items[index] = currentSequence.Next;
                }

                currentSequence.Next = null;
            }
        }
    }

    // ImageLib.pas:9169
    public void LinkToImageLibrary()
    {
        if (!Linked)
        {
            for (int i = 0, last = Count - 1; i <= last; i++)
            {
                ImageSequence? sequence = _items[i];
                while (sequence is not null)
                {
                    sequence.LinkToImageLibrary();
                    sequence = sequence.Next;
                }
            }

            // A link that throws leaves the list open, and the next reader links every sequence again.
            Linked = true;
        }
    }

    // ImageLib.pas:9228
    public LibraryImage? GetPreviewImage()
    {
        LibraryImage? result = null;
        int index = 0;
        while (index != Count && result is null)
        {
            ImageSequence? sequence = _items[index];
            while (sequence is not null && result is null)
            {
                result = sequence.GetPreviewImage();
                sequence = sequence.Next;
            }

            index += 1;
        }

        return result;
    }

    // ImageLib.pas:9270
    // { Shows the layers of Index for Frame without looping; returns False when no layer has an
    //   image for Frame }
    public bool Show(int index, int x, int y, int frame, in LockedSurface lockedSurface)
    {
        bool result = false;
        if (index < Count)
        {
            ImageSequence? sequence = _items[index];
            while (sequence is not null)
            {
                int imageIndex = sequence.GetUnloopedFrameIndex(frame);
                if (imageIndex != -1)
                {
                    result = true;
                    if (ImageDraw.Optional(sequence.ImageLibrary, index: imageIndex) is { } drawnImage)
                    {
                        drawnImage.Show(x + sequence.OffsetX, y + sequence.OffsetY, lockedSurface);
                    }
                }

                sequence = sequence.Next;
            }
        }

        return result;
    }

    // ImageLib.pas:9293
    public int GetFramesCount(int index)
    {
        int result = 0;
        if (index < Count)
        {
            ImageSequence? sequence = _items[index];
            while (sequence is not null)
            {
                int sequenceFrameCount = sequence.TotalSequenceFrames;
                if (sequenceFrameCount > result)
                {
                    result = sequenceFrameCount;
                }

                sequence = sequence.Next;
            }
        }

        return result;
    }

    // ImageLib.pas:9311
    public void ShowLooped(int index, int x, int y, int frame, in LockedSurface lockedSurface)
    {
        if (index < Count)
        {
            ImageSequence? sequence = _items[index];
            while (sequence is not null)
            {
                int imageIndex = sequence.GetFrameIndex(frame, offset: 0);
                if (imageIndex != -1)
                {
                    if (ImageDraw.Optional(sequence.ImageLibrary, index: imageIndex) is { } drawnImage)
                    {
                        drawnImage.Show(x + sequence.OffsetX, y + sequence.OffsetY, lockedSurface);
                    }
                }

                sequence = sequence.Next;
            }
        }
    }

    // ImageLib.pas:9330
    public void ShowLooped(int index, int x, int y, int frame, int offset, in LockedSurface lockedSurface)
    {
        if (index < Count)
        {
            ImageSequence? sequence = _items[index];
            while (sequence is not null)
            {
                int imageIndex = sequence.GetFrameIndex(frame, offset);
                if (imageIndex != -1)
                {
                    if (ImageDraw.Optional(sequence.ImageLibrary, index: imageIndex) is { } drawnImage)
                    {
                        drawnImage.Show(x + sequence.OffsetX, y + sequence.OffsetY, lockedSurface);
                    }
                }

                sequence = sequence.Next;
            }
        }
    }

    public sealed class ImageSequencesAccessor(ImageSequenceList target)
    {
        // The image files of the game fill the slots the rules name, so the readers read on. An empty
        // slot still answers null. A reader that tests the slot asks ItemOrNull.
        [AllowNull]
        public ImageSequence this[int index] { get => target.ItemOrNull(index)!; set => target.SetImageSequence(index, sequence: value); }
    }

    public ImageSequencesAccessor ImageSequences => new(this);
    public bool Linked { get; private set; }
    public ImageLibraryManager? ImageLibraryManager { get; internal set; } = imageLibraryManager;
    public CustomImageLibrary? ImageLibrary { get; } = imageLibrary;
}
