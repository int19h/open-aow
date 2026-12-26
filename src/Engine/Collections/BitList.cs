// Translated from Engine.pas.
using System.Globalization;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;

using Aow.Rtl;

using static Aow.Rtl.DelphiFormat;
using static Aow.Rtl.DelphiStrings;

namespace Aow.Engine.Collections;

public partial class BitList : Persistent, IReadOnlyList<bool>
{
    internal Memory<byte> List { get; set; } = Memory<byte>.Empty;

    private int _count;
    private int _capacity;
    // The default as its stored Boolean byte. A loaded byte other than 0 and 1 stays as it is: a
    // nonzero byte fills new bits, Get past the end reads its low bit, and the comparisons with an
    // item compare the whole byte, as the original's Boolean comparisons do.
    private int _default;

    // Engine.pas:4743
    internal void SetCapacity(int newCapacity)
    {
        if (newCapacity < _count || newCapacity > EngineServices.MaxListSize)
        {
            Error("List capacity out of bounds (%d)", value: newCapacity);
        }

        newCapacity = (newCapacity + 31) & ~0b0001_1111;
        if (newCapacity != _capacity)
        {
            if (newCapacity == 0)
            {
                List = Memory<byte>.Empty;
            }
            else
            {
                byte[] resized = new byte[newCapacity >>> 3];
                List.Span[..Math.Min(List.Length, resized.Length)].CopyTo(resized);
                List = resized;
            }
            _capacity = newCapacity;
            for (int index = _count; index <= newCapacity - 1; index++)
            {
                Put(index, bit: _default != 0);
            }
        }
    }

    // Engine.pas:4758
    internal void SetCount(int newCount)
    {
        if (newCount is < 0 or > EngineServices.MaxListSize)
        {
            Error("List count out of bounds (%d)", value: newCount);
        }

        if (newCount > _capacity)
        {
            SetCapacity(newCount);
        }

        if (newCount > _count)
        {
            int oldCount = _count;
            _count = newCount;
            for (int index = oldCount, last = _count - 1; index <= last; index++)
            {
                Put(index, bit: _default != 0);
            }
        }
        else
        {
            _count = newCount;
        }
    }

    // Engine.pas:4798
    internal string GetItemString()
    {
        string result = "";
        for (int index = 0, last = _count - 1; index <= last; index++)
        {
            if (DefaultByte(Get(index)) != _default)
            {
                result = $"{result}{index.ToString(CultureInfo.InvariantCulture)},";
            }
        }

        return !IsEmpty(result) ? Copy(result, index: 1, count: result.Length - 1) : result;
    }

    // Engine.pas:4834. The enumerator yields Get(i) for each slot, so the count is the loop's.
    internal int GetBitsSet() => this.Count(static bit => bit);

    // Engine.pas:4843
    internal int GetBitsCleared() => this.Count(static bit => !bit);

    // Engine.pas:4683
    protected internal virtual void Grow() => SetCapacity(_capacity + 32);

    // Engine.pas:4571
    public override void Dispose() => Clear();

    // Engine.pas:4576
    public override void Assign(Persistent? source)
    {
        if (source is BitList bitList)
        {
            _count = bitList._count;
            SetCapacity(bitList._count);
            DelphiMemory.Move(bitList.List.Span[..(((_count + 31) >>> 5) * 4)], destination: List.Span[..(((_count + 31) >>> 5) * 4)], count: ((_count + 31) >>> 5) * 4);
            _default = bitList._default;
        }
        else
        {
            base.Assign(source);
        }
    }

    // Engine.pas:4590
    public int Add(bool bit)
    {
        int result = _count;
        if (result == _capacity)
        {
            Grow();
        }

        Put(_count, bit);
        return result;
    }

    // Engine.pas:4597
    public void Clear()
    {
        SetCount(0);
        SetCapacity(0);
    }

    /// <summary>The image <c>TBitList.SaveToStream</c> (Engine.pas:4791) writes, the default as its stored byte.</summary>
    internal BitListImage SaveImage()
        => new((byte)_default, _count, Bits: List.Span[..((_count + 7) >>> 3)].ToArray());

    /// <summary>
    /// <c>TBitList.LoadFromStream</c> (Engine.pas:4782) from a stored image. A default byte other
    /// than 0 and 1 stays that byte. <paramref name="raiseCountToCapacity"/> defaults to the raise
    /// <c>SetCapacity</c> does through <c>Put</c>, so a caller that omits it keeps that count.
    /// The game's load passes the emulation flag. With the flag clear, the count stays the stored
    /// count. The bytes after the stored bits stay out of the count (deviations.md).
    /// </summary>
    internal void LoadImage(BitListImage image, bool raiseCountToCapacity = true)
    {
        Clear();
        _default = image.Default;
        _count = image.Count;
        SetCapacity(_count);
        Span<byte> bits = List.Span;
        image.Bits.CopyTo(bits);
        if (image.ReadPast is { } readPast)
        {
            readPast.Span[..Math.Min(readPast.Length, bits.Length - image.Bits.Length)].CopyTo(bits[image.Bits.Length..]);
        }

        if (!raiseCountToCapacity)
        {
            RestoreStoredCount(image.Count);
        }
    }

    // SetCapacity has raised the count through Put. The game's load puts the stored count back.
    private void RestoreStoredCount(int storedCount) => SetCount(storedCount);

    public int Capacity { get => _capacity; set => SetCapacity(value); }
    public int Count { get => _count; internal set => SetCount(value); }
    public bool Default { get => _default != 0; internal set => _default = DefaultByte(value); }

    public bool this[int index] { get => Get(index); set => Put(index, bit: value); }

    public string ItemString => GetItemString();
    public int BitsSet => GetBitsSet();
    public int BitsCleared => GetBitsCleared();

    private static int DefaultByte(bool bit) => bit ? 1 : 0;

    // Engine.pas:4613
    protected internal static void Error(string message, int value) => throw new ArgumentOutOfRangeException(paramName: null, message: Format(message, args: [value]));

    // The bits from the first to the last in index order, read through the indexer. Each step
    // reads the count again, as the index loop over a live count does.
    public IEnumerator<bool> GetEnumerator()
    {
        for (int i = 0; i < Count; i++)
        {
            yield return this[i];
        }
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
}
