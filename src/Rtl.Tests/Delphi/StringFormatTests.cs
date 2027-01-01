using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using Assert = Xunit.Assert;

namespace Aow.Rtl.Tests;

public sealed class StringFormatTests
{
    private static void Same(string format, params FormatArg[] arguments)
    {
        string ansi = format;
        Exception? error = Record.Exception(() => DelphiFormat.Format(ansi, args: arguments));
        if (error is null)
        {
            Assert.Equal(DelphiFormat.Format(ansi, args: arguments), DelphiFormat.Format(format, args: arguments));
        }
        else
        {
            Assert.Equal(Assert.IsType<FormatException>(error).Message,
            Assert.Throws<FormatException>(() => DelphiFormat.Format(format, args: arguments)).Message);
        }
    }

    [Fact]
    public void FormatMatchesEveryFormatProbeInput()
    {
        Same("%s", "abc");
        Same("%d", -123);
        Same("%x", 255);
        Same("%x", -1);
        Same("%6s", "abc");
        Same("%6d", -12);
        Same("%6x", 255);
        Same("%.2s", "abcd");
        Same("%.5d", -12);
        Same("%.6x", 255);
        Same("%-6s", "abc");
        Same("%-6.4d", 12);
        Same("%*d", 6, 12);
        Same("%.*s", 2, "abcd");
        Same("%*.*x", 8, 4, 255);
        Same("%1:s/%0:d/%1:s", 7, "abc");
        Same("%1:d/%d/%0:d", 10, 20, 30);
        Same("%1:*.*s", 99, 6, 2, "abcd");
        Same("%% %d %%", 5);
        Same("%3s", "");
        Same("%.0s", "abc");
        Same("%.0d", 0);
        Same("%d", 1, 2);
        Same("%d", "abc");
        Same("%s %d", "abc");
        Same("%q", 1);
        Same("%2:d", 1);
        Same("%*d", "bad", 1);
    }

    [Fact]
    public void FormatMatchesTaggedKindsAndParserEdges()
    {
        foreach (string message in new[] { "%", "%3", "%-", "%.", "%0:", "%*", "%.*", "abc%" })
        {
            Same(message);
        }

        Same("%.16d", 7);
        Same("%.15d", 7);
        Same("%.0s", (byte)'A');
        Same("%u", -1);
        Same("%D", int.MinValue);
        Same("%X", int.MinValue);
        Same("%p", new PointerArg(uint.MaxValue));
        Same("%10.2P", new PointerArg(1));
        Same("%s", PCharStrings.FromPChar(Ptr<byte>.Unbox("abc\0def")));
        Same("%s", "a\0b");
        Same("%*:*s", 1, 2, "bc");
        Same("%*d", false, 1);
        Same("%*d", "x", 1);
        Same("%0:1:s", 7, "abcdef");
        Same("%:s", "abc");
        foreach (string kind in new[] { "%e", "%f", "%g", "%n", "%m" })
        {
            Same(kind, 1.25);
        }

        foreach (FormatArg argument in new FormatArg[] { true, 1.25, new object(), (object?)null, new PointerArg(0) })
        {
            Same("%s", argument);
        }

        Same("%p", 1);
        Same("%d", (byte)'a');
        Same("%0:1:d", 7, "abcdef");
        Assert.Equal("A", DelphiFormat.Format("%.0s", 'A'));
        Assert.Equal("abc", DelphiFormat.Format("%s", "abc\0def"[..3]));
        Assert.Equal("€\0Ÿ", DelphiFormat.Format("€\0%s", 'Ÿ'));
    }

    private sealed class SampleObject;

    // An exhaustive switch over the cases. A case added to FormatArg fails this with CS8509.
    private static string CaseOf(FormatArg argument) => argument switch
    {
        int value => string.Create(CultureInfo.InvariantCulture, handler: $"Integer {value}"),
        bool value => $"Boolean {value}",
        char value => $"Char U+{(int)value:X4}",
        double value => string.Create(CultureInfo.InvariantCulture, handler: $"Extended {value}"),
        string value => $"String {value}",
        PointerArg value => $"Pointer {value.Value:X8}",
        object value => $"Object {value.GetType().Name}",
        null => "null",
    };

    [Fact]
    public void EveryConversionSelectsItsCase()
    {
        using StringMode mode = new(false);
        // Integers. A constant that fits a byte stays an Integer, a narrower integer widens to one.
        Assert.Equal("Integer 7", CaseOf(7));
        Assert.Equal("Integer 1", CaseOf(1));
        Assert.Equal("Integer -2147483648", CaseOf(int.MinValue));
        Assert.Equal("Integer -2", CaseOf(-2));
        Assert.Equal("Integer -3", CaseOf(-3));
        Assert.Equal("Integer 65535", CaseOf(65_535));
        Assert.Equal("Integer 65", CaseOf((int)(byte)65));
        // A Delphi Char is a byte and enters through the frozen map.
        Assert.Equal("Char U+0041", CaseOf((byte)65));
        Assert.Equal("Char U+20AC", CaseOf((byte)0x80));
        Assert.Equal("Char U+0081", CaseOf((byte)0x81));
        Assert.Equal("Char U+0178", CaseOf((byte)0x9F));
        Assert.Equal("Char U+00FF", CaseOf((byte)0xFF));
        byte delphiChar = 0x80;
        Assert.Equal("Char U+20AC", CaseOf(delphiChar));
        // A string element is a char and keeps its value.
        Assert.Equal("Char U+0041", CaseOf('A'));
        Assert.Equal("Char U+20AC", CaseOf('€'));
        Assert.Equal("Char U+0080", CaseOf('\u0080'));
        Assert.Equal("Char U+0178", CaseOf("xŸ"[1]));
        // Booleans, floating values and the unsigned and long integers, which widen to Extended.
        Assert.Equal("Boolean True", CaseOf(true));
        Assert.Equal("Boolean False", CaseOf(false));
        Assert.Equal("Extended 1.25", CaseOf(1.25));
        Assert.Equal("Extended 1.5", CaseOf(1.5f));
        Assert.Equal("Extended 9", CaseOf(9u));
        Assert.Equal("Extended 11", CaseOf(11L));
        // Strings. A nil string reads as empty outside strict mode.
        Assert.Equal("String abc", CaseOf("abc"));
        Assert.Equal("String ", CaseOf(""));
        Assert.Equal("String ", CaseOf((string?)null));
        // Objects. A nil object is the union's null, like the default value.
        Assert.Equal("Object Object", CaseOf(new object()));
        Assert.Equal("Object SampleObject", CaseOf(new SampleObject()));
        Assert.Equal("null", CaseOf((object?)null));
        Assert.Equal("null", CaseOf(default));
        Assert.Equal("Pointer FFFFFFFF", CaseOf(new PointerArg(uint.MaxValue)));
        // The same conversions in a collection expression and in a params span.
        SampleObject sampleObject = new();
        FormatArg[] list = [7, (byte)0x80, '\u0080', true, 1.25, "s", sampleObject, (object?)null, new PointerArg(1)];
        Assert.Equal(new[] { "Integer 7", "Char U+20AC", "Char U+0080", "Boolean True", "Extended 1.25", "String s",
            "Object SampleObject", "null", "Pointer 00000001" }, list.Select(CaseOf));
        Assert.Equal("7 € € \u0080 x", DelphiFormat.Format("%d %s %s %s %s", 7, (byte)0x80, '€', '\u0080', "x"));
        Assert.Equal("7 € x", DelphiFormat.Format("%d %s %s", args: [7, (byte)0x80, "x"]));
    }

    [Fact]
    public void EveryCaseHoldsItsValue()
    {
        object itemObject = new();
        Assert.Equal(7, ((FormatArg)7).Value);
        Assert.Equal('€', ((FormatArg)(byte)0x80).Value);
        Assert.Equal('\u0080', ((FormatArg)'\u0080').Value);
        Assert.True(((FormatArg)true).Value is true);
        Assert.Equal(1.25, ((FormatArg)1.25).Value);
        Assert.Equal("abc", ((FormatArg)"abc").Value);
        Assert.Same(itemObject, new FormatArg(itemObject).Value);
        Assert.Equal(new PointerArg(3), ((FormatArg)new PointerArg(3)).Value);
        Assert.Null(new FormatArg((object?)null).Value);
        Assert.Null(default(FormatArg).Value);
        Assert.True(((FormatArg)0).HasValue);
        Assert.True(((FormatArg)false).HasValue);
        Assert.True(((FormatArg)"").HasValue);
        Assert.False(new FormatArg((object?)null).HasValue);
        Assert.False(default(FormatArg).HasValue);
        Assert.True(((FormatArg)int.MinValue).TryGetValue(out int integer) && integer == int.MinValue);
        Assert.False(((FormatArg)int.MinValue).TryGetValue(out char _));
        Assert.True(((FormatArg)(-0.0)).TryGetValue(out double negativeZero) && double.IsNegative(negativeZero));
        Assert.False(((FormatArg)'A').TryGetValue(out int _));
        Assert.False(((FormatArg)"A").TryGetValue(out char _));
    }

    [Fact]
    public void TheConversionsAreTheCasesAndTheDelphiChar()
    {
        Type type = typeof(FormatArg);
        Assert.True(type.IsValueType);
        Assert.True(typeof(IUnion).IsAssignableFrom(type));
        Assert.True(type.IsDefined(typeof(UnionAttribute)));
        string[] cases = [.. type.GetConstructors().Select(constructor => constructor.GetParameters()).Where(parameters => parameters.Length == 1)
            .Select(parameters => parameters[0].ParameterType.Name).Order(StringComparer.Ordinal)];
        Assert.Equal(new[] { "Boolean", "Char", "Double", "Int32", "Object", "PointerArg", "String" }, cases);
        string[] conversions = [.. type.GetMethods(BindingFlags.Public | BindingFlags.Static).Where(method => method.Name == "op_Implicit")
            .Select(method => method.GetParameters()[0].ParameterType.Name).Order(StringComparer.Ordinal)];
        Assert.Equal(new[] { "Boolean", "Byte", "Char", "Double", "Int32", "PointerArg", "String" }, conversions);
    }

    public static TheoryData<string, string, string> Conversions()
    {
        // Each row: an argument, a conversion and the result or the error message.
        const string integer = "Integer format argument required", text = "String format argument required";
        const string pointer = "Pointer format argument required", unsupported = "Unsupported format at 1";
        TheoryData<string, string, string> data = [];
        string[][] table =
        [
            ["int", "-7", "4294967289", "FFFFFFF9", text, pointer],
            ["byte", integer, integer, integer, "€", pointer],
            ["char", integer, integer, integer, "€", pointer],
            ["char80", integer, integer, integer, "\u0080", pointer],
            ["bool", integer, integer, integer, text, pointer],
            ["double", integer, integer, integer, text, pointer],
            ["string", integer, integer, integer, "abc", pointer],
            ["object", integer, integer, integer, text, pointer],
            ["nil", integer, integer, integer, text, pointer],
            ["default", integer, integer, integer, text, pointer],
            ["pointer", integer, integer, integer, text, "0000BEEF"],
        ];
        string[] letters = ["d", "u", "x", "s", "p"];
        foreach (string[] row in table)
        {
            for (int i = 0; i < letters.Length; i++)
            {
                data.Add(row[0], $"%{letters[i]}", row[i + 1]);
                data.Add(row[0], $"%{letters[i].ToUpperInvariant()}", row[i + 1]);
            }
            foreach (string other in new[] { "%e", "%f", "%g", "%n", "%m", "%q" })
            {
                data.Add(row[0], other, unsupported);
            }
        }
        return data;
    }

    // Each arm is a FormatArg. A natural type of object would put every arm on the object case.
    private static FormatArg Argument(string name) => name switch
    {
        "int" => new(-7),
        "byte" => (FormatArg)(byte)0x80,
        "char" => new('€'),
        "char80" => new('\u0080'),
        "bool" => new(true),
        "double" => new(1.25),
        "string" => new("abc"),
        "object" => new(new object()),
        "nil" => new((object?)null),
        "default" => default,
        "pointer" => new(new PointerArg(0xBEEF)),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    [Theory]
    [MemberData(nameof(Conversions))]
    public void EveryCaseMeetsEveryConversionCharacter(string argument, string format, string expected)
    {
        FormatArg value = Argument(argument);
        string actual;
        try
        {
            actual = DelphiFormat.Format(format, value);
        }
        catch (FormatException error)
        {
            actual = error.Message;
        }
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void OnlyAnIntegerSetsAStarWidth()
    {
        foreach (string name in new[] { "byte", "char", "char80", "bool", "double", "string", "object", "nil", "default", "pointer" })
        {
            Assert.Equal("1", DelphiFormat.Format("%*d", Argument(name), 1));
        }

        Assert.Equal("    1", DelphiFormat.Format("%*d", 5, 1));
        Assert.Equal("1    ", DelphiFormat.Format("%-*d", 5, 1));
        Assert.Equal("ab", DelphiFormat.Format("%.*s", 2, "abc"));
        // A Delphi Char byte is no count, so the precision is 0.
        Assert.Equal("", DelphiFormat.Format("%.*s", (byte)2, "abc"));
        // Precision truncates a string and leaves a Char whole, from a byte or a char.
        Assert.Equal("€", DelphiFormat.Format("%.0s", (byte)0x80));
        Assert.Equal("€", DelphiFormat.Format("%.0s", '€'));
        Assert.Equal("", DelphiFormat.Format("%.0s", "€"));
    }
}
