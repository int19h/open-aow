// Translated from ImageLib.pas.
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.InteropServices;

using Aow.Rtl;
using static Aow.Rtl.DelphiConversions;
using static Aow.Rtl.DelphiFormat;
using static Aow.Rtl.DelphiMemory;
using static Aow.Rtl.DelphiStrings;

namespace Aow.Game.Draw.Images;

public class FrameTableList : Persistent
{
    // ImageLib.pas line 9440. Past 64 the list grows by a quarter, past 8 by 16, and otherwise by 4.
    private const int QuarterGrowthFrom = 64;
    private const int StepGrowthFrom = 8;
    private const int StepGrowth = 16;
    private const int SmallGrowth = 4;

    // ImageLib.pas lines 9504 and 9515. A Delphi list stops at this capacity.
    private const int MaxCapacity = 134_217_727;

    // ImageLib.pas line 9599 keeps the comma and the digits, and drops every other character.
    private const byte Comma = 44;
    private const byte DigitZero = 48;
    private const byte DigitNine = 57;

    private int _count;
    private int _capacity;
    private int _defaultValue;

    // ImageLib.pas:9434
    protected internal int Get(int index)
    {
        if (index < 0 || index >= _count)
        {
            Error("List index out of bounds (%d)", value: index);
        }

        return List[index];
    }

    // ImageLib.pas:9440
    protected internal virtual void Grow()
    {
        int delta = _capacity > QuarterGrowthFrom ? _capacity / 4 : _capacity > StepGrowthFrom ? StepGrowth : SmallGrowth;
        SetCapacity(_capacity + delta);
    }

    // ImageLib.pas:9486
    // { Unlike TList.Put, an index past the end grows the list }
    protected internal void Put(int index, int imageIndex)
    {
        if (index < 0)
        {
            Error("List index out of bounds (%d)", value: index);
        }

        if (index >= _count)
        {
            SetCount(index + 1);
        }

        List[index] = imageIndex;
    }

    // ImageLib.pas:9506
    protected internal void SetCapacity(int newCapacity)
    {
        if (newCapacity < _count || newCapacity > MaxCapacity)
        {
            Error("List capacity out of bounds (%d)", value: newCapacity);
        }

        if (newCapacity != _capacity)
        {
            List = ReallocArray(List, count: newCapacity);
            _capacity = newCapacity;
        }
    }

    // ImageLib.pas:9517
    protected internal void SetCount(int newCount)
    {
        if (newCount is < 0 or > MaxCapacity)
        {
            Error("List count out of bounds (%d)", value: newCount);
        }

        if (newCount > _capacity)
        {
            SetCapacity(newCount);
        }

        if (newCount > _count)
        {
            // FillChar: each byte of a new item is the low byte of the default.
            List.AsSpan(_count, length: newCount - _count).Fill(unchecked((byte)_defaultValue * 0x0101_0101));
        }

        _count = newCount;
    }

    // ImageLib.pas:9365
    public override void Assign(Persistent? source)
    {
        if (source is FrameTableList frameTableList)
        {
            SetCapacity(frameTableList._count);
            _count = frameTableList._count;
            MoveElements(frameTableList.List, sourceIndex: 0, destination: List, destinationIndex: 0, _count);
            _defaultValue = frameTableList._defaultValue;
        }
        else
        {
            base.Assign(source);
        }
    }

    // ImageLib.pas:9379
    public int Add(int imageIndex)
    {
        int result = _count;
        if (result == _capacity)
        {
            Grow();
        }

        List[result] = imageIndex;
        _count += 1;
        return result;
    }

    // ImageLib.pas:9387
    public void Clear()
    {
        SetCount(0);
        SetCapacity(0);
    }

    // ImageLib.pas:9467
    public int Last() => Get(_count - 1);

    // ImageLib.pas:9566
    public void LoadFromStream(Stream stream)
    {
        int count = default;
        Clear();
        stream.ReadExactly(Bytes.Of(ref _defaultValue));
        stream.ReadExactly(Bytes.Of(ref count));
        SetCapacity(count);
        stream.ReadExactly(MemoryMarshal.AsBytes(List.AsSpan(0, length: count)));
        _count = count;
    }

    /// <summary><see cref="LoadFromStream"/> from a stored default and stored items.</summary>
    internal void LoadItems(int defaultValue, IReadOnlyList<int> items)
    {
        Clear();
        _defaultValue = defaultValue;
        SetCapacity(items.Count);
        for (int i = 0; i < items.Count; i++)
        {
            List[i] = items[i];
        }

        _count = items.Count;
    }

    // ImageLib.pas:9578
    public void SaveToStream(Stream stream)
    {
        stream.Write(Bytes.Of(ref _defaultValue));
        stream.Write(Bytes.Of(ref _count));
        stream.Write(MemoryMarshal.AsBytes(List.AsSpan(0, length: _count)));
    }

    // ImageLib.pas:9586
    // { The items separated by commas }
    public string GetItemString()
        => _count == 0
            ? ""
            : string.Join(
                separator: ",",
                values: List.Take(_count).Select(static item => item.ToString(CultureInfo.InvariantCulture)));

    // ImageLib.pas:9597
    // { Reads items separated by commas; other characters than digits are dropped, an empty item
    //   is 0 }
    public void SetItemString(string text)
    {
        int position = text.Length;
        for (; position >= 1; position -= 1)
        {
            if (Cp1252.Byte(text[position - 1]) is not (Comma or (>= DigitZero and <= DigitNine)))
            {
                text = Delete(text, index: position, count: 1);
            }
        }

        Clear();
        position = Pos(",", haystack: text);
        while (!IsEmpty(text))
        {
            string itemText;
            if (position != 0)
            {
                itemText = Copy(text, index: 1, count: position - 1);
                text = Delete(text, index: 1, count: position);
            }
            else
            {
                itemText = text;
                text = "";
            }

            int imageIndex = !IsEmpty(itemText) ? StrToInt(itemText) : 0;

            _ = Add(imageIndex);
            position = Pos(",", haystack: text);
        }
    }

    public int Capacity { get => _capacity; set => SetCapacity(value); }
    public int Count { get => _count; internal set => SetCount(value); }

    public int this[int index] { get => Get(index); set => Put(index, imageIndex: value); }

    // ReallocArray gives null for a capacity of 0, and a table without items reads none.
    [AllowNull]
    public int[] List { get; private set; }
    public int DefaultValue { get => _defaultValue; init => _defaultValue = value; }
    public string ItemString => GetItemString();

    // ImageLib.pas:9401
    public static void Error(string message, int value) => throw new ArgumentOutOfRangeException(paramName: null, message: Format(message, args: [value]));
}
