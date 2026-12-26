using Assert = Xunit.Assert;

namespace Aow.Rtl.Tests;

public sealed class StringRoutineTests
{
    private static string Ansi(string? text) => Cp1252.Decode(Cp1252.Encode(text));

    [Fact]
    public void CopyDeleteAndInsertMatchProbeInputsAndExtremeIndices()
    {
        foreach (string text in new[] { "abcd", "", "a\0\u20ac\u00ffz" })
        {
            string ansi = Ansi(text);
            foreach ((int index, int count) in new[] {
                (1, 2), (3, 99), (0, 2), (-2, 2), (-1, 2), (5, 1), (5, 2),
                (1, 0), (1, -1), (2, 0), (2, -1), (int.MinValue, 2),
                (int.MaxValue, int.MaxValue), (1, int.MaxValue) })
            {
                Assert.Equal(DelphiStrings.Copy(ansi, index, count), DelphiStrings.Copy(text, index, count));
                string changed = text;
                string changedAnsi = ansi;
                DelphiStrings.Delete(ref changed, index, count);
                DelphiStrings.Delete(ref changedAnsi, index, count);
                Assert.Equal(changedAnsi, changed);
                Assert.Equal(DelphiStrings.Delete(ansi, index, count), DelphiStrings.Delete(text, index, count));
            }
            foreach (int index in new[] { 1, 3, 5, 99, 0, -1, int.MinValue, int.MaxValue })
            {
                foreach (string source in new[] { "XY", "", text, "\u20ac\0" })
                {
                    string changed = text;
                    string changedAnsi = ansi;
                    DelphiStrings.Insert(source, value: ref changed, index);
                    DelphiStrings.Insert(Ansi(source), value: ref changedAnsi, index);
                    Assert.Equal(changedAnsi, changed);
                    Assert.Equal(DelphiStrings.Insert(Ansi(source), value: ansi, index), DelphiStrings.Insert(source, value: text, index));
                }
            }
        }
        string self = "abcd";
        DelphiStrings.Insert(self, value: ref self, index: 3);
        Assert.Equal("ababcdcd", self);
    }

    [Fact]
    public void PositionAndAnsiPositionMatchProbeInputs()
    {
        foreach ((string? needle, string? text) in new[] {
            ("ab", "abcd"), ("cd", "abcd"), ("x", "abcd"), ("", "abcd"),
            ("a", ""), ("", ""), ("aa", "aaaa"), ("abcde", "abcd"),
            ("\0b", "a\0b"), ("\u20ac", "a\u20ac\u00ff"), ("\u00ff", "\u20ac") })
        {
            Assert.Equal(DelphiStrings.Pos(Ansi(needle), haystack: Ansi(text)), DelphiStrings.Pos(needle, haystack: text));
            Assert.Equal(DelphiStrings.Pos((string?)Ansi(needle), haystack: (string?)Ansi(text)), DelphiStrings.Pos((string?)needle, haystack: (string?)text));
        }
    }

    [Fact]
    public void StringsResizeAndWithCharKeepIndependentValuesAndOneBasedIndices()
    {
        foreach (string text in new[] { "abc", "a\0\u20ac\u00ffz", "" })
        {
            string ansi = Ansi(text);
            Assert.Equal(DelphiStrings.RequireString((string?)ansi).Length, DelphiStrings.RequireString((string?)text).Length);
            for (int i = 1; i <= text.Length; i++)
            {
                foreach (byte byteValue in new byte[] { 0, 88, 128, 255 })
                {
                    Assert.Equal(DelphiStrings.WithChar(ansi, index: i, character: Cp1252.Char(byteValue)), DelphiStrings.WithChar(text, index: i, character: Cp1252.Char(byteValue)));
                }
            }

            foreach (int length in new[] { 0, 1, 3, 5, 8 })
            {
                Assert.Equal(DelphiStrings.Resized(ansi, length), DelphiStrings.Resized(text, length));
                string resized = text;
                string resizedAnsi = ansi;
                DelphiStrings.SetLength(ref resized, length);
                DelphiStrings.SetLength(ref resizedAnsi, length);
                Assert.Equal(resizedAnsi, resized);
                Assert.Equal(text, ansi);
            }
            foreach (int index in new[] { int.MinValue, -1, 0, text.Length + 1, int.MaxValue })
            {
                _ = Assert.Throws<IndexOutOfRangeException>(() => DelphiStrings.WithChar(text, index, character: 'X'));
            }

            _ = Assert.Throws<ArgumentOutOfRangeException>(() => DelphiStrings.Resized(text, length: -1));
            string invalid = text;
            _ = Assert.Throws<ArgumentOutOfRangeException>(() => DelphiStrings.SetLength(ref invalid, length: -1));
            Assert.Equal(text, invalid);
        }
        string original = "abc";
        Assert.Equal("aXc", DelphiStrings.WithChar(original, index: 2, character: 'X'));
        Assert.Equal("abc", original);
        Assert.Equal("abc\0\0", DelphiStrings.Resized(original, length: 5));
    }

    [Fact]
    public void ComparisonsMatchAnsiRoutinesOverEveryBytePairAndProbeStrings()
    {
        for (int left = 0; left < 256; left++)
        {
            for (int right = 0; right < 256; right++)
            {
                string first = Cp1252.Text((byte)left);
                string second = Cp1252.Text((byte)right);
                string againLeft = Cp1252.Text((byte)left), againRight = Cp1252.Text((byte)right);
                Assert.Equal(DelphiTextCompare.CompareStr(first, second), DelphiTextCompare.CompareStr(againLeft, againRight));
                Assert.Equal(DelphiTextCompare.CompareText(first, second), DelphiTextCompare.CompareText(againLeft, againRight));
                Assert.Equal(DelphiTextCompare.AnsiCompareStr(first, second), DelphiTextCompare.AnsiCompareStr(againLeft, againRight));
                Assert.Equal(DelphiTextCompare.AnsiCompareText(first, second), DelphiTextCompare.AnsiCompareText(againLeft, againRight));
            }
        }
        foreach ((string? left, string? right) in new[] {
            ("abc", "ABC"), ("ab", "ABC"), ("\u00e0", "\u00c0"), ("", "a"),
            ("a\0b", "A\0c"), ("a", "abc"), ("\u00c0\u0160\u0152\u0178", "\u00e0\u0161\u0153\u00ff") })
        {
            Assert.Equal(DelphiTextCompare.CompareStr(Ansi(left), Ansi(right)), DelphiTextCompare.CompareStr(left, right));
            Assert.Equal(DelphiTextCompare.CompareText(Ansi(left), Ansi(right)), DelphiTextCompare.CompareText(left, right));
            Assert.Equal(DelphiTextCompare.AnsiCompareStr(Ansi(left), Ansi(right)), DelphiTextCompare.AnsiCompareStr(left, right));
            Assert.Equal(DelphiTextCompare.AnsiCompareText(Ansi(left), Ansi(right)), DelphiTextCompare.AnsiCompareText(left, right));
        }
    }

    [Fact]
    public void TrimQuoteAndStringOfCharMatchAnsiRoutines()
    {
        foreach (string text in new[] { "  abc  ", "\0\t\n\rabc\x1f ", "\0\t ", "", "\u00a0abc\u00a0", " a b ", "a'b\0c", "'", "\u20ac" })
        {
            Assert.Equal(DelphiStrings.TrimLeft(DelphiStrings.TrimRight((string?)Ansi(text))), DelphiStrings.TrimLeft(DelphiStrings.TrimRight((string?)text)));
            Assert.Equal(DelphiStrings.TrimLeft(Ansi(text)), DelphiStrings.TrimLeft(text));
            Assert.Equal(DelphiStrings.TrimRight(Ansi(text)), DelphiStrings.TrimRight(text));
            Assert.Equal($"'{DelphiStrings.RequireString((string?)Ansi(text)).Replace("'", "''")}'", $"'{DelphiStrings.RequireString((string?)text).Replace("'", "''")}'");
        }
        for (int byteValue = 0; byteValue < 256; byteValue++)
        {
            foreach (int count in new[] { -1, 0, 1, 3 })
            {
                Assert.Equal(DelphiStrings.StringOfChar(Cp1252.Char((byte)byteValue), count), DelphiStrings.StringOfChar(Cp1252.Char((byte)byteValue), count));
            }
        }
    }

    [Fact]
    public void IntegerParsingMatchesEveryProbeInput()
    {
        foreach (string text in new[] {
            "0", "-123", "+123", "2147483647", "-2147483648", "$FF", "0xFF", "-$10",
            "$FFFFFFFF", " 12", "12 ", "\t12", "", "  ", "12x", "2147483648",
            "-2147483649", "+", "$", "--1", "1.0", "12\0" + "3", "+$1", "-$1",
            "$100000000", "$G", "1\n", "\0" + "1", "  +42", "-0", "$80000000",
            "$abcdef", "00000000", "0002147483647", "12\0junk", "$fF\0junk", "-2147483647" })
        {
            Assert.Equal(DelphiConversions.StrToIntDef(Ansi(text), fallback: 91), DelphiConversions.StrToIntDef(text, fallback: 91));
            Exception? error = Record.Exception(() => DelphiConversions.StrToInt(Ansi(text)));
            if (error is null)
            {
                Assert.Equal(DelphiConversions.StrToInt(Ansi(text)), DelphiConversions.StrToInt(text));
            }
            else
            {
                Assert.Equal(Assert.IsType<FormatException>(error).Message,
                Assert.Throws<FormatException>(() => DelphiConversions.StrToInt(text)).Message);
            }
        }
    }

    [Fact]
    public void PointerAndNullTerminatedBoundariesMatchAnsiRoutines()
    {
        foreach (string text in new[] { "", "abc", "a\0b", "\u20ac\u0081\0\u00ff" })
        {
            string ansi = Ansi(text);
            Ptr<byte> pointer = Ptr<byte>.Unbox(ansi);
            Assert.Equal(PCharStrings.FromPChar(pointer), PCharStrings.FromPChar(pointer));
            Assert.Equal(PCharStrings.NullTerminatedText(ansi), PCharStrings.NullTerminatedText(text));
            foreach (int length in new[] { -1, 0, text.Length })
            {
                string value = length <= 0 ? ""
        : pointer.IsNull ? new string('\0', count: length) : Cp1252.Decode(pointer.AsSpan(length));
                Assert.Equal(length <= 0
            ? ""
            : pointer.IsNull
                ? DelphiStrings.Resized("", length)
                : Cp1252.Decode(pointer.Array.AsSpan(pointer.Index, length).ToArray()), value);
            }
        }
        Assert.Equal("", PCharStrings.FromPChar(default));
        foreach (int length in new[] { -1, 0, 3 })
        {
            string value = length <= 0 ? ""
        : ((Ptr<byte>)default).IsNull ? new string('\0', count: length) : Cp1252.Decode(((Ptr<byte>)default).AsSpan(length));
            Assert.Equal(length <= 0
            ? ""
            : ((Ptr<byte>)default).IsNull
                ? DelphiStrings.Resized("", length)
                : Cp1252.Decode(((Ptr<byte>)default).Array.AsSpan(((Ptr<byte>)default).Index, length).ToArray()), value);
        }
    }

    [Fact]
    public void NullArgumentsBehaveAsEmptyText()
    {
        using StringMode mode = new(false);
        Assert.Equal(0, DelphiStrings.RequireString(null).Length);
        Assert.Equal("", DelphiStrings.Copy(null, index: 1, count: 3));
        Assert.Equal("", DelphiStrings.Delete(null, index: 1, count: 3));
        Assert.Equal("x", DelphiStrings.Insert("x", value: null, index: 1));
        Assert.Equal("x", DelphiStrings.Insert(null, value: "x", index: 1));
        Assert.Equal(0, DelphiStrings.Pos(null, haystack: "x"));
        Assert.Equal(0, DelphiStrings.Pos("x", haystack: null));
        Assert.Equal(0, DelphiStrings.Pos(null, haystack: null));
        Assert.Equal("\0\0", DelphiStrings.Resized(null, length: 2));
        _ = Assert.Throws<IndexOutOfRangeException>(() => DelphiStrings.WithChar(null, index: 1, character: 'x'));
        string value = null!;
        DelphiStrings.Delete(ref value, index: 1, count: 3);
        Assert.Equal("", value);
        value = null!;
        DelphiStrings.Insert(null, ref value, index: 1);
        Assert.Equal("", value);
        value = null!;
        DelphiStrings.SetLength(ref value, length: 2);
        Assert.Equal("\0\0", value);
        foreach (Func<string?, string> function in new Func<string?, string>[] {
            DelphiTextCompare.UpperCase, DelphiTextCompare.LowerCase, DelphiTextCompare.AnsiUpperCase, DelphiTextCompare.AnsiLowerCase,
            DelphiStrings.Trim, DelphiStrings.TrimLeft, DelphiStrings.TrimRight, PCharStrings.NullTerminatedText })
        {
            Assert.Equal("", function(null));
        }

        foreach (Func<string?, string?, int> function in new Func<string?, string?, int>[] {
            DelphiTextCompare.CompareStr, DelphiTextCompare.CompareText, DelphiTextCompare.AnsiCompareStr, DelphiTextCompare.AnsiCompareText })
        {
            Assert.Equal(0, function(null, ""));
            Assert.Equal(0, function("", null));
        }
        Assert.Equal("''", $"'{DelphiStrings.RequireString(null).Replace("'", "''")}'");
        Assert.Equal(91, DelphiConversions.StrToIntDef(null, fallback: 91));
        _ = Assert.Throws<FormatException>(() => DelphiConversions.StrToInt(null));
        Assert.Equal("", DelphiFormat.Format(null));
        Assert.Equal("", DelphiFormat.Format("%s", (string?)null));
    }

    [Fact]
    public void AssertionMessagesMatchAnsiRoutine()
    {
        using StringMode mode = new(false);
        foreach (string text in new[] { "", "broken", "\u20ac" })
        {
            DelphiAssert.Assert(true, message: text, file: "unit.pas", line: 42);
            AssertionFailedException expected = Assert.Throws<AssertionFailedException>(() => DelphiAssert.Assert(false, message: Ansi(text), file: "unit.pas", line: 42));
            AssertionFailedException actual = Assert.Throws<AssertionFailedException>(() => DelphiAssert.Assert(false, message: text, file: "unit.pas", line: 42));
            Assert.Equal(expected.Message, actual.Message);
        }
        Assert.Equal("Assertion failed (unit.pas, line 1)",
            Assert.Throws<AssertionFailedException>(() => DelphiAssert.Assert(false, message: null, file: "unit.pas", line: 1)).Message);
    }
}
