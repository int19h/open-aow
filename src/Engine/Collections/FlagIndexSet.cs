// The stored form of a Delphi TBitList, held as the set of marked indices.
using System.Globalization;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;

namespace Aow.Engine.Collections;

/// <summary>
/// The marked indices of a stored bit list, in ascending order.
/// <see cref="Count"/> is the stored length, not the number of marks.
/// <see cref="Default"/> is the stored default byte, and a loaded byte other than 0 and 1 stays that byte.
/// A read at a negative index, or at an index at or past <see cref="Count"/>, returns the low bit of
/// <see cref="Default"/>. A write at or past <see cref="Count"/> grows the length and marks each new
/// index when <see cref="Default"/> is not 0. A negative write throws before the set changes.
/// The save image is that default, that length and those marks, and the tail bits of the last byte
/// equal the default bit, the bytes <c>TBitList.SaveToStream</c> writes (Engine.pas:4791).
/// </summary>
public sealed class FlagIndexSet
{
    private readonly List<int> _marked = [];

    /// <summary>The stored length. A mark lives at an index below it.</summary>
    public int Count { get; private set; }

    /// <summary>The stored default byte.</summary>
    public byte Default { get; private set; }

    /// <summary>The marked indices below <see cref="Count"/>, in ascending order.</summary>
    public IReadOnlyList<int> Marked => _marked;

    /// <summary>
    /// The mark at <paramref name="index"/>, or the low bit of <see cref="Default"/> when the index
    /// is negative or at or past <see cref="Count"/>. This is <c>TBitList.Get</c> (Engine.pas:4646).
    /// </summary>
    public bool Read(int index) => (uint)index < (uint)Count
        ? _marked.BinarySearch(index) >= 0
        : (Default & 1) != 0;

    /// <summary>
    /// Marks or clears <paramref name="index"/>. An index at or past <see cref="Count"/> grows the
    /// length to <c>index + 1</c> and marks the gap when <see cref="Default"/> is not 0, as
    /// <c>TBitList.Put</c> does through <c>SetCount</c> (Engine.pas:4660, 4758). A negative index
    /// throws "List index out of bounds (N)" before the set changes. An index whose new length
    /// passes <see cref="EngineServices.MaxListSize"/> throws "List count out of bounds (N)".
    /// </summary>
    public void Write(int index, bool marked)
    {
        if (index < 0)
        {
            throw new ArgumentOutOfRangeException(paramName: null, message: $"List index out of bounds ({index.ToString(CultureInfo.InvariantCulture)})");
        }

        if (index >= EngineServices.MaxListSize)
        {
            int count = unchecked(index + 1);
            throw new ArgumentOutOfRangeException(paramName: null, message: $"List count out of bounds ({count.ToString(CultureInfo.InvariantCulture)})");
        }

        if (index >= Count)
        {
            if (Default != 0)
            {
                for (int gap = Count; gap < index; gap++)
                {
                    SetPresent(gap, present: true);
                }
            }

            Count = index + 1;
        }

        SetPresent(index, present: marked);
    }

    /// <summary>Drops every mark and sets the stored length to 0. The default byte stays.</summary>
    public void Clear()
    {
        _marked.Clear();
        Count = 0;
    }

    /// <summary>The image <c>TBitList.SaveToStream</c> writes.</summary>
    internal BitListImage SaveImage()
    {
        byte[] bits = new byte[(Count + 7) >> 3];
        foreach (int index in _marked)
        {
            if ((uint)index < (uint)Count)
            {
                bits[index >> 3] |= (byte)(1 << (index & 7));
            }
        }

        if ((Count & 7) != 0 && bits.Length != 0)
        {
            bits[^1] |= ExpectedTail(Default, count: Count);
        }

        return new BitListImage(Default, Count, bits);
    }

    /// <summary>
    /// <c>TBitList.LoadFromStream</c> (Engine.pas:4782) from a stored image. The new bits are filled
    /// as <c>SetCapacity</c> fills them, then the stored bytes and <see cref="BitListImage.ReadPast"/>
    /// replace that fill. <paramref name="raiseCountToCapacity"/> keeps the count <c>SetCapacity</c>
    /// raises to the next multiple of 32. With the flag clear, the count stays the stored count.
    /// </summary>
    internal void LoadImage(BitListImage image, bool raiseCountToCapacity = true)
    {
        if (image.Count is < 0 or > EngineServices.MaxListSize)
        {
            throw new ArgumentOutOfRangeException(paramName: null, message: $"List count out of bounds ({image.Count.ToString(CultureInfo.InvariantCulture)})");
        }

        int capacity = (image.Count + 31) & ~0b0001_1111;
        byte[] buffer = new byte[capacity >> 3];
        if (image.Default != 0)
        {
            Array.Fill(buffer, value: (byte)0xFF);
        }

        image.Bits.CopyTo(buffer.AsSpan());
        if (image.ReadPast is { } readPast)
        {
            readPast.Span[..Math.Min(readPast.Length, buffer.Length - image.Bits.Length)].CopyTo(buffer.AsSpan(image.Bits.Length));
        }

        _marked.Clear();
        Default = image.Default;
        Count = raiseCountToCapacity ? capacity : image.Count;
        for (int index = 0; index < Count; index++)
        {
            if ((buffer[index >> 3] & (1 << (index & 7))) != 0)
            {
                _marked.Add(index);
            }
        }
    }

    /// <summary>
    /// Replaces the marks in the bytes that follow the stored bit bytes. A load that emulates the
    /// original writes the following members there (Engine.pas:4743 to 4789). Bytes past the stored
    /// length stay out of the set.
    /// </summary>
    internal void WriteExtraBits(int storedByteCount, ReadOnlySpan<byte> extra)
    {
        int limit = (Count + 7) >> 3;
        for (int i = 0; i < extra.Length && storedByteCount + i < limit; i++)
        {
            int first = (storedByteCount + i) << 3;
            byte value = extra[i];
            for (int bit = 0; bit < 8 && first + bit < Count; bit++)
            {
                SetPresent(first + bit, present: (value & (1 << bit)) != 0);
            }
        }
    }

    // The tail bits past count in the last byte. The same fill as Formats.Original.BitListCodec.ExpectedTail.
    private static byte ExpectedTail(byte defaultValue, int count)
    {
        int used = count & 0b0111;
        return used == 0 || defaultValue == 0 ? (byte)0 : (byte)(0xFF << used);
    }

    private void SetPresent(int index, bool present)
    {
        int found = _marked.BinarySearch(index);
        if (present)
        {
            if (found < 0)
            {
                _marked.Insert(~found, item: index);
            }
        }
        else if (found >= 0)
        {
            _marked.RemoveAt(found);
        }
    }
}
