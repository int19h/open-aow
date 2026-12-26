using System.Globalization;
using Xunit.Abstractions;
using static Aow.Rtl.DelphiRounding;
using static Aow.Rtl.DelphiStrings;
using Assert = Xunit.Assert;

namespace Aow.Rtl.Tests;

public sealed class ProbeFactAttribute(string name) : FactAttribute
{
    public string Recording { get; } = name;
}

internal sealed class ProbeLines(string name)
{
    private readonly string[] _lines = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Probes", $"{name}.txt"));
    private int _position;

    internal string Current => _lines[_position];

    internal void Fact(string label, object value)
    {
        string actual = $"{label} {Convert.ToString(value, provider: CultureInfo.InvariantCulture)}";
        Assert.True(_position < _lines.Length, userMessage: $"{name}: extra line {actual}");
        Assert.True(_lines[_position] == actual,
            userMessage: $"{name}.txt:{_position + 1} [{label}] expected <{_lines[_position]}> actual <{actual}>");
        _position++;
    }

    internal void End()
    {
        Fact("end", value: _position);
        Assert.Equal(_lines.Length, _position);
    }

    // The recording names the Delphi class the original raised. The probe selects which class a
    // .NET type stands for. A type with no row fails the test.
    private static readonly Dictionary<string, Dictionary<Type, string>> s_delphiNames = new()
    {
        ["format"] = new()
        {
            [typeof(FormatException)] = "EConvertError",
        },
        ["strings"] = new()
        {
            [typeof(FormatException)] = "EConvertError",
            [typeof(ArgumentOutOfRangeException)] = "ERangeError",
        },
        ["streams"] = new()
        {
            [typeof(EndOfStreamException)] = "EReadError",
            [typeof(IOException)] = "EWriteError",
        },
        ["lists"] = new()
        {
            [typeof(ArgumentOutOfRangeException)] = "EListError",
            [typeof(InvalidOperationException)] = "EStringListError",
            [typeof(ArgumentException)] = "EStringListError",
        },
    };

    internal string DelphiName(Exception error)
        => s_delphiNames.TryGetValue(name, out Dictionary<Type, string>? table)
        && table.TryGetValue(error.GetType(), out string? delphi)
            ? delphi
            : throw new Xunit.Sdk.XunitException($"{name} has no Delphi name for {error.GetType().Name}");

    internal string Thrown(Action action)
    {
        try
        {
            action();
        }
        catch (Exception error)
        {
            return DelphiName(error);
        }

        throw new Xunit.Sdk.XunitException($"{name} returned where the recording names an exception");
    }
}

public sealed class ProbeTests(ITestOutputHelper output)
{
    [ProbeFact("random")]
    public void RandomFixture()
    {
        DelphiRandomGenerator generator = new();
        ProbeLines probe = new("random");
        foreach (int bound in new[] { 2, 6, 10, 100, 1_000, 65_536, int.MaxValue, 0, 1 })
        {
            generator.Seed = 123_456_789;
            probe.Fact($"initial_seed_n_{bound}", value: generator.Seed);
            for (int callIndex = 1; callIndex <= 1_000; callIndex++)
            {
                int value = generator.Next(bound);
                probe.Fact($"n_{bound}_call_{callIndex}_seed", value: generator.Seed);
                probe.Fact($"n_{bound}_call_{callIndex}_value", value);
            }
        }
        generator.Seed = 123_456_789;
        probe.Fact("initial_seed_float", value: generator.Seed);
        for (int callIndex = 1; callIndex <= 1_000; callIndex++)
        {
            double value = generator.NextDouble();
            probe.Fact($"float_call_{callIndex}_seed", value: generator.Seed);
            probe.Fact($"float_call_{callIndex}_scale_1048576", value: Trunc(value * 1_048_576));
        }
        generator.Seed = 0;
        int next = generator.Next(10);
        probe.Fact("seed_zero_next_seed", value: generator.Seed);
        probe.Fact("seed_zero_value", value: next);
        generator.Seed = -1;
        next = generator.Next(10);
        probe.Fact("seed_neg1_next_seed", value: generator.Seed);
        probe.Fact("seed_neg1_value", value: next);
        probe.End();
    }

    [ProbeFact("floats")]
    public void FloatsFixture()
    {
        ProbeLines probe = new("floats");
        for (int index = -8; index <= 8; index++)
        {
            double x = index / 2.0;
            probe.Fact($"round_half_index_{index}", value: Round(x));
            probe.Fact($"trunc_half_index_{index}", value: Trunc(x));
            probe.Fact($"int_half_index_{index}_scale_1048576", value: Trunc(Math.Truncate(x) * 1_048_576));
            probe.Fact($"frac_half_index_{index}_scale_1048576", value: Trunc((double.IsInfinity(x)
        ? throw new ArithmeticException("Invalid floating point operation") : x - Math.Truncate(x)) * 1_048_576));
        }
        probe.Fact("round_below_pos_half", value: Round(2.5 - (1.0 / 1_048_576)));
        probe.Fact("round_above_pos_half", value: Round(2.5 + (1.0 / 1_048_576)));
        probe.Fact("round_below_neg_half", value: Round(-2.5 - (1.0 / 1_048_576)));
        probe.Fact("round_above_neg_half", value: Round(-2.5 + (1.0 / 1_048_576)));
        for (int index = -3; index <= 3; index++)
        {
            double x = index / 4.0;
            probe.Fact($"quarter_trunc_{index}", value: Trunc(x));
            probe.Fact($"quarter_int_{index}_scale_1048576", value: Trunc(Math.Truncate(x) * 1_048_576));
            probe.Fact($"quarter_frac_{index}_scale_1048576", value: Trunc((double.IsInfinity(x)
        ? throw new ArithmeticException("Invalid floating point operation") : x - Math.Truncate(x)) * 1_048_576));
        }
        probe.Fact("integer_divide_7_2_scale_1048576", value: Trunc(7.0 / 2 * 1_048_576));
        probe.Fact("integer_divide_neg7_2_scale_1048576", value: Trunc(-7.0 / 2 * 1_048_576));
        probe.Fact("integer_divide_1_3_scale_1048576", value: Trunc(1.0 / 3 * 1_048_576));
        probe.Fact("trunc_large_pos", value: Trunc(123_456.75));
        probe.Fact("trunc_large_neg", value: Trunc(-123_456.75));
        probe.End();
    }

    [ProbeFact("strings")]
    public void StringsFixture()
    {
        ProbeLines probe = new("strings");
        void Bytes(string label, string value) => probe.Fact(label, value: Convert.ToHexString(Ptr<byte>.Unbox(value).Array.AsSpan(0, value.Length)));
        string source = "abcd";
        foreach ((string? label, int index, int count) in new[] {
            ("start",1,2), ("tail",3,99), ("zero_index",0,2), ("negative_index",-2,2),
            ("past_end",5,1), ("zero_count",1,0), ("negative_count",1,-1) })
        {
            Bytes($"copy_{label}", value: Copy(source, index, count));
        }

        Bytes("copy_empty", value: Copy("", index: 1, count: 4));
        foreach ((string? label, int index, int count) in new[] {
            ("start",1,2), ("tail",3,99), ("zero_index",0,2), ("negative_index",-1,2),
            ("past_end",5,2), ("zero_count",2,0), ("negative_count",2,-1) })
        {
            string edited = source;
            Delete(ref edited, index, count);
            Bytes($"delete_{label}", value: edited);
        }
        foreach ((string? label, int index) in new[] {
            ("start",1), ("middle",3), ("end",5), ("past_end",99), ("zero_index",0), ("negative_index",-1) })
        {
            string edited = source;
            Insert("XY", value: ref edited, index);
            Bytes($"insert_{label}", value: edited);
        }
        Bytes("insert_empty_source", value: Insert("", value: source, index: 2));
        Bytes("insert_empty_target", value: Insert("XY", value: "", index: 1));
        string self = source;
        Insert(self, value: ref self, index: 3);
        Bytes("insert_self", value: self);
        probe.Fact("pos_start", value: Pos("ab", haystack: source));
        probe.Fact("pos_end", value: Pos("cd", haystack: source));
        probe.Fact("pos_absent", value: Pos("x", haystack: source));
        probe.Fact("pos_empty_needle", value: Pos("", haystack: source));
        probe.Fact("pos_empty_haystack", value: Pos("a", haystack: ""));
        probe.Fact("pos_both_empty", value: Pos("", haystack: ""));
        probe.Fact("pos_first_repeat", value: Pos("aa", haystack: "aaaa"));
        probe.Fact("pos_long_needle", value: Pos("abcde", haystack: source));
        probe.Fact("pos_embedded_zero", value: Pos("\0b", haystack: "a\0b"));
        probe.Fact("prefix_lt", value: Cp1252.Compare("ab", "abc") < 0 ? 1 : 0);
        probe.Fact("prefix_gt", value: Cp1252.Compare("abc", "ab") > 0 ? 1 : 0);
        probe.Fact("empty_lt", value: Cp1252.Compare("", "a") < 0 ? 1 : 0);
        probe.Fact("prefix_le", value: Cp1252.Compare("ab", "abc") <= 0 ? 1 : 0);
        probe.Fact("prefix_ge", value: Cp1252.Compare("abc", "ab") >= 0 ? 1 : 0);
        probe.Fact("equal", value: source == "abcd" ? 1 : 0);
        probe.Fact("unequal", value: source != "abc" ? 1 : 0);
        probe.Fact("high_byte_lt", value: Cp1252.Compare("\u20AC", "\u00FF") < 0 ? 1 : 0);
        probe.Fact("high_vs_ascii_gt", value: Cp1252.Compare("\u20AC", "z") > 0 ? 1 : 0);
        probe.Fact("embedded_zero_compare", value: Cp1252.Compare("a\0b", "a\0c") < 0 ? 1 : 0);
        source = "abc";
        string alias = source;
        source = WithChar(source, index: 2, character: 'X');
        Bytes("alias_mutated", value: source);
        Bytes("alias_original", value: alias);
        alias = WithChar(alias, index: 1, character: 'Z');
        Bytes("alias_second_write", value: alias);
        Bytes("alias_first_preserved", value: source);
        source = "a\0\u20AC\u00FFz";
        Bytes("binary_string", value: source);
        probe.Fact("binary_length", value: RequireString((string?)source).Length);
        alias = source;
        SetLength(ref alias, length: 3);
        Bytes("setlength_shrink", value: alias);
        Bytes("setlength_alias", value: source);
        SetLength(ref alias, length: 0);
        Bytes("setlength_empty", value: alias);

        SysUtilsProbeTests.StringsRemaining(probe, output);
    }

    [ProbeFact("integers")]
    public void IntegersFixture()
    {
        ProbeLines probe = new("integers");
        int integerValue = int.MaxValue, rightInteger = 1;
        probe.Fact("add_max_1", value: unchecked(integerValue + rightInteger));
        integerValue = int.MinValue;
        probe.Fact("sub_min_1", value: unchecked(integerValue - rightInteger));
        integerValue = 65_536;
        probe.Fact("mul_65536_65536", value: unchecked(integerValue * integerValue));
        integerValue = int.MaxValue;
        probe.Fact("mul_max_2", value: unchecked(integerValue * 2));
        integerValue = int.MinValue;
        probe.Fact("neg_min", value: unchecked(-integerValue));
        integerValue = int.MaxValue;
        probe.Fact("inc_max", value: unchecked(++integerValue));
        probe.Fact("dec_min", value: unchecked(--integerValue));
        byte byteValue = 255;
        probe.Fact("byte_inc_max", value: unchecked(++byteValue));
        byteValue = 255;
        probe.Fact("byte_plus_max", value: unchecked((byte)(byteValue + 1)));
        byteValue = 0;
        probe.Fact("byte_dec_min", value: unchecked(--byteValue));
        ushort wordValue = 65_535;
        probe.Fact("word_inc_max", value: unchecked(++wordValue));
        wordValue = 65_535;
        probe.Fact("word_plus_max", value: unchecked((ushort)(wordValue + 1)));
        wordValue = 0;
        probe.Fact("word_dec_min", value: unchecked(--wordValue));
        sbyte shortIntValue = 127;
        probe.Fact("shortint_inc_max", value: unchecked(++shortIntValue));
        shortIntValue = 127;
        probe.Fact("shortint_plus_max", value: unchecked((sbyte)(shortIntValue + 1)));
        shortIntValue = -128;
        probe.Fact("shortint_dec_min", value: unchecked(--shortIntValue));
        short smallIntValue = 32_767;
        probe.Fact("smallint_inc_max", value: unchecked(++smallIntValue));
        smallIntValue = 32_767;
        probe.Fact("smallint_plus_max", value: unchecked((short)(smallIntValue + 1)));
        smallIntValue = -32_768;
        probe.Fact("smallint_dec_min", value: unchecked(--smallIntValue));
        byteValue = 255;
        wordValue = 65_535;
        probe.Fact("byte_promote_add", value: byteValue + byteValue);
        probe.Fact("word_promote_add", value: wordValue + wordValue);
        probe.Fact("byte_promote_sub", value: 0 - byteValue);
        probe.Fact("word_promote_mul", value: unchecked(wordValue * wordValue));
        for (int signCase = 0; signCase < 4; signCase++)
        {
            integerValue = (signCase & 1) != 0 ? -7 : 7;
            rightInteger = (signCase & 0b10) != 0 ? -2 : 2;
            probe.Fact($"div_{integerValue}_{rightInteger}", value: integerValue / rightInteger);
            probe.Fact($"mod_{integerValue}_{rightInteger}", value: integerValue % rightInteger);
            integerValue -= integerValue % rightInteger;
            probe.Fact($"exact_div_sign_{signCase}", value: integerValue / rightInteger);
            probe.Fact($"exact_mod_sign_{signCase}", value: integerValue % rightInteger);
        }
        integerValue = 0;
        rightInteger = -2;
        probe.Fact("div_zero_neg2", value: integerValue / rightInteger);
        probe.Fact("mod_zero_neg2", value: integerValue % rightInteger);
        integerValue = -1;
        for (int shiftCount = 0; shiftCount <= 33; shiftCount++)
        {
            probe.Fact($"shr_neg1_{shiftCount}", value: integerValue >>> shiftCount);
            probe.Fact($"shl_neg1_{shiftCount}", value: integerValue << shiftCount);
        }
        shortIntValue = -1;
        smallIntValue = -1;
        probe.Fact("shortint_shr_neg1_1", value: shortIntValue >>> 1);
        probe.Fact("smallint_shr_neg1_1", value: smallIntValue >>> 1);
        probe.Fact("byte_shl_8", value: byteValue << 8);
        probe.Fact("word_shl_16", value: wordValue << 16);
        integerValue = int.MinValue;
        probe.Fact("shr_min_1", value: integerValue >>> 1);
        integerValue = -7;
        probe.Fact("shr_neg7_1", value: integerValue >>> 1);
        probe.Fact("ord_true", value: true ? 1 : 0);
        probe.Fact("ord_false", value: false ? 1 : 0);
        foreach (int sampleInteger in new[] { 0, 1, 2, 255, 256, -1 })
        {
            byte raw = unchecked((byte)sampleInteger);
            probe.Fact($"boolean_raw_{sampleInteger}", value: (int)raw);
            probe.Fact($"boolean_branch_{sampleInteger}", value: raw != 0 ? 1 : 0);
            probe.Fact($"boolean_eq_true_{sampleInteger}", value: raw == 1 ? 1 : 0);
            // DCC32 emits XOR DL,1 then AND EDX,$7F for Ord(not Bool).
            probe.Fact($"boolean_not_{sampleInteger}", value: (raw ^ 1) & 0b0111_1111);
        }
        probe.End();
    }
}
