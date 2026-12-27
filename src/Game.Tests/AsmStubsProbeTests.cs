using System.Buffers.Binary;
using System.Globalization;
using System.Runtime.InteropServices;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Game.World.Structures;
using Aow.Graphics;
using Xunit.Sdk;

namespace Aow.Game.Tests;

// Recomputes the native asm-stubs recording by calling the product routines.
// Each buffer starts filled with the byte A5, and the fills begin at element 1.
// HPtoHXs stores four bytes at each shortint argument, which aliases Small[1] and Small[7].
// The zero-count triple fill is aimed 12 bytes before an unmapped page, so the span stops at 12 bytes.
// The negative bit write views a 64-byte block from offset 32, and index -1 stores into byte 31.
[Collection("Engine")]
[EngineState]
public sealed class AsmStubsProbeTests
{
    private readonly record struct Family(string Name, string[] Prefixes);

    private static readonly int[] s_counts = [0, 1, 2, 7, 8, 9];

    private static readonly int[] s_values = [0, -1, 0x12345678, int.MinValue, 1, int.MaxValue];

    private static readonly int[] s_indices = [-1, 0, 1, 7, 8, 31, 32, 63, 64, 129];

    private static readonly Family[] s_families =
    [
        new("bit get and put", Prefixes: ["Engine.TBitList.Get", "Engine.TBitList.Put"]),
        new("bit load and save", Prefixes: ["Engine.TBitList.Load", "Engine.TBitList.Save"]),
        new("explored flags", Prefixes: ["AoWE.TAoWMapField."]),
        new("razed state", Prefixes: ["Mine.TMine.GetRazed", "Teleport.TTeleport.GetRazed"]),
        new("ability bits", Prefixes: ["AoWE.TCustomAbilityList.", "AoWE.TAbstractUnit.GetAbilitySet"]),
        new("graphics fills", Prefixes: ["GFXE."]),
        new("hex coordinates", Prefixes: ["HSEngine.HXtoV", "HSEngine.HXtoH", "HSEngine.HVtoHX", "HSEngine.HPtoHXs", "HSEngine.HPtoHX"]),
        new("hex walk", Prefixes: ["HSEngine.WalkToNextHN"]),
    ];

    private static readonly string[] s_lines = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Probes", "asm-stubs.txt"));

    // The recording names the Delphi class. A type missing from this table fails the test.
    private static readonly Dictionary<Type, string> s_delphiNames = new()
    {
        [typeof(ArgumentOutOfRangeException)] = "EListError",
        [typeof(AccessViolationException)] = "EAccessViolation",
    };

    private static string DelphiName(Exception error)
        => s_delphiNames.TryGetValue(error.GetType(), out string? name)
            ? name
            : throw new XunitException($"asm-stubs has no Delphi name for {error.GetType().Name}");

    [Fact]
    public void MapExplored() => Check(2, actual: ExploredLines());

    [Fact]
    public void Razed() => Check(3, actual: RazedLines());

    [Fact]
    public void AbilityBits() => Check(4, actual: AbilityLines());

    [Fact]
    public void GraphicsFills() => Check(5, actual: GraphicsLines());

    [Fact]
    public void HexCoordinates() => Check(6, actual: HexLines());

    [Fact]
    public void HexWalk() => Check(7, actual: WalkLines());

    [Fact]
    public void RecordingClaimsEveryFact()
    {
        int facts = 0;
        for (int i = 0; i < s_lines.Length; i++)
        {
            if (i == s_lines.Length - 1)
            {
                Assert.True(s_lines[i] == "end 23971", userMessage: $"asm-stubs.txt line {i + 1} expected <end 23971> actual <{s_lines[i]}>");
                continue;
            }

            int family = FamilyOf(s_lines[i]);
            Assert.True(family >= 0, userMessage: $"asm-stubs.txt line {i + 1} has no routine family <{s_lines[i]}>");
            facts++;
        }

        Assert.Equal(23_971, facts);
    }

    private static void Check(int family, List<string> actual)
    {
        string name = s_families[family].Name;
        int index = 0;
        for (int line = 0; line < s_lines.Length; line++)
        {
            if (FamilyOf(s_lines[line]) != family)
            {
                continue;
            }

            if (index >= actual.Count)
            {
                Assert.Fail($"{name} asm-stubs.txt line {line + 1} produced no line for <{s_lines[line]}>");
            }

            if (actual[index] != s_lines[line])
            {
                Assert.Fail($"{name} asm-stubs.txt line {line + 1} expected <{s_lines[line]}> actual <{actual[index]}>");
            }

            index++;
        }

        if (index != actual.Count)
        {
            Assert.Fail($"{name} extra line <{actual[index]}>");
        }
    }

    private static int FamilyOf(string line)
    {
        int space = line.IndexOf(' ');
        string label = space < 0 ? line : line[..space];
        int best = -1;
        int length = -1;
        for (int i = 0; i < s_families.Length; i++)
        {
            foreach (string prefix in s_families[i].Prefixes)
            {
                if (label.StartsWith(prefix, comparisonType: StringComparison.Ordinal) && prefix.Length > length)
                {
                    best = i;
                    length = prefix.Length;
                }
            }
        }

        return best;
    }

    private static List<string> ExploredLines()
    {
        List<string> lines = [];
        MapField field = new(null) { Holder = EngineFixture.Engine };
        for (int j = 0; j < s_values.Length; j++)
        {
            field.FieldFlags = s_values[j];
            for (int i = -2; i <= 34; i++)
            {
                string label = $"{Decrement(j)}_{Decrement(i)}";
                AddNumber(lines, label: $"AoWE.TAoWMapField.GetExplored_{label}", value: field.GetExplored(PlayerId.FromOriginal(i)) ? 1 : 0);
                field.SetExplored(PlayerId.FromOriginal(i), isExplored: false);
                AddHex(lines, label: $"AoWE.TAoWMapField.SetExplored_clear_{label}", value: field.FieldFlags);
                field.SetExplored(PlayerId.FromOriginal(i), isExplored: true);
                AddHex(lines, label: $"AoWE.TAoWMapField.SetExplored_set_{label}", value: field.FieldFlags);
            }
        }

        for (int i = 0; i < s_values.Length; i++)
        {
            for (int j = 0; j < s_values.Length; j++)
            {
                field.FieldFlags = 0;
                field.SetExploredRaw(PlayerId.FromOriginal(s_values[i]), exploredValue: s_values[j]);
                string tag = $"{Decrement(i)}_{Decrement(j)}";
                AddHex(lines, label: $"AoWE.TAoWMapField.SetExplored_raw_{tag}", value: field.FieldFlags);
                AddNumber(lines, label: $"AoWE.TAoWMapField.GetExplored_extreme_{tag}", value: field.GetExplored(PlayerId.FromOriginal(s_values[i])) ? 1 : 0);
            }
        }

        return lines;
    }

    private static List<string> RazedLines()
    {
        List<string> lines = [];
        Mine mine = new(null) { Holder = EngineFixture.Engine };
        Teleport teleport = new(null) { Holder = EngineFixture.Engine };
        for (int i = 0; i <= 255; i++)
        {
            mine.State = i.TruncateToByte();
            teleport.State = (Teleport.States)(ulong)i;
            AddNumber(lines, label: $"Mine.TMine.GetRazed_{Decrement(i)}", value: mine.GetRazed() ? 1 : 0);
            AddNumber(lines, label: $"Teleport.TTeleport.GetRazed_{Decrement(i)}", value: teleport.GetRazed() ? 1 : 0);
        }

        return lines;
    }

    private static List<string> AbilityLines()
    {
        List<string> lines = [];
        AbilityOwner abilities = new(null) { Holder = EngineFixture.Engine };
        Troop troop = new(null) { Holder = EngineFixture.Engine };
        // The routines of the original grow a count that never shrinks. The indices ascend, so it is the last one and one more.
        int count = 0;
        for (int i = 1; i < s_indices.Length; i++)
        {
            EngineFixture.GiveAbility(abilities, abilityId: AbilityId.FromInt32(s_indices[i]));
            count = OriginalAbilityBits.CountFor(abilities.OwnAbilities);
            AddNumber(lines, label: $"AoWE.TCustomAbilityList.SetAbSet_count_{Decrement(i)}", value: count);
            for (int k = -1; k <= count; k++)
            {
                AddNumber(lines, label: $"AoWE.TCustomAbilityList.GetAbSet_{Decrement(i)}_{Decrement(k)}", value: abilities.HasOwnAbility(AbilityId.FromInt32(k)) ? 1 : 0);
            }

            abilities.RemoveOwnAbility(AbilityId.FromInt32(s_indices[i]));
            AddNumber(lines, label: $"AoWE.TCustomAbilityList.SetAbSet_clear_{Decrement(i)}", value: abilities.HasOwnAbility(AbilityId.FromInt32(s_indices[i])) ? 1 : 0);
        }

        for (int j = 0; j <= 1; j++)
        {
            for (int i = 0; i <= count - 1; i++)
            {
                if (((i + j) & 1) == 0)
                {
                    abilities.RemoveOwnAbility(AbilityId.FromInt32(i));
                }
                else
                {
                    EngineFixture.GiveAbility(abilities, abilityId: AbilityId.FromInt32(i));
                }
            }

            troop.AssignAbility(abilities);
            for (int i = -1; i <= count + 1; i++)
            {
                AddNumber(lines, label: $"AoWE.TAbstractUnit.GetAbilitySet_{Decrement(j)}_{Decrement(i)}", value: troop.HasAbility(AbilityId.FromInt32(i)) ? 1 : 0);
            }
        }

        return lines;
    }

    private static List<string> GraphicsLines()
    {
        List<string> lines = [];
        int[] ints = new int[12];
        ushort[] words = new ushort[12];
        TripleByteSlot[] quads = new TripleByteSlot[12];
        for (int i = 0; i < s_counts.Length; i++)
        {
            for (int j = 0; j < s_values.Length; j++)
            {
                string tag = $"{Decrement(i)}_{Decrement(j)}";
                FillA5(ints);
                Blit.FillInteger(MemoryMarshal.AsBytes(ints.AsSpan())[4..], count: s_counts[i], value: s_values[j]);
                FillA5(words);
                Blit.FillWord(MemoryMarshal.AsBytes(words.AsSpan())[2..], count: s_counts[i], value: s_values[j]);
                for (int k = 0; k < 12; k++)
                {
                    AddHex(lines, label: $"GFXE.FillInt_{tag}_{Decrement(k)}", value: ints[k]);
                    AddHex(lines, label: $"GFXE.FillWord_{tag}_{Decrement(k)}", value: words[k]);
                }

                if (s_counts[i] > 0)
                {
                    FillA5(quads);
                    Blit.FillTripleByte(MemoryMarshal.AsBytes(quads.AsSpan()), count: s_counts[i], value: s_values[j]);
                    for (int k = 0; k < 3; k++)
                    {
                        AddHex(lines, label: $"GFXE.FillTrippleByte_{tag}_{Decrement(k)}_A", value: quads[k].A);
                        AddHex(lines, label: $"GFXE.FillTrippleByte_{tag}_{Decrement(k)}_B", value: quads[k].B);
                        AddHex(lines, label: $"GFXE.FillTrippleByte_{tag}_{Decrement(k)}_C", value: quads[k].C);
                        AddHex(lines, label: $"GFXE.FillTrippleByte_{tag}_{Decrement(k)}_D", value: quads[k].D);
                    }
                }
            }
        }

        try
        {
            Blit.FillTripleByte((Span<byte>)(new byte[12]), count: 0, value: 0x12345678);
        }
        catch (Exception e)
        {
            AddText(lines, label: "GFXE.FillTrippleByte_zero", value: DelphiName(e));
        }

        return lines;
    }

    private static List<string> HexLines()
    {
        List<string> lines = [];
        byte[] small = new byte[12];
        for (int i = -65; i <= 65; i++)
        {
            for (int j = -3; j <= 3; j++)
            {
                string tag = $"{Decrement(i)}_{Decrement(j)}";
                AddNumber(lines, label: $"HSEngine.HXtoV_{tag}", value: HexGeometry.HexToV(i, j));
                AddNumber(lines, label: $"HSEngine.HXtoH_{tag}", value: HexGeometry.HexToH(i, j));
                (int x, int y) = HexGeometry.HVtoHex(i, vAxis: j);
                AddNumber(lines, label: $"HSEngine.HVtoHX_X_{tag}", value: x);
                AddNumber(lines, label: $"HSEngine.HVtoHX_Y_{tag}", value: y);
                (x, y) = HexGeometry.PixelToHex(i, vertical: j);
                AddNumber(lines, label: $"HSEngine.HPtoHX_X_{tag}", value: x);
                AddNumber(lines, label: $"HSEngine.HPtoHX_Y_{tag}", value: y);
                small.AsSpan().Fill(0xA5);
                // HPtoHXs stores each result as a 32-bit integer through a Shortint var parameter,
                // so the three bytes after each target change too. The port has no such routine
                // (layout rule): the recording is reproduced from the values PixelToHex gives.
                BinaryPrimitives.WriteInt32LittleEndian(small.AsSpan(1), value: x);
                BinaryPrimitives.WriteInt32LittleEndian(small.AsSpan(7), value: y);
                for (int k = 0; k < 12; k++)
                {
                    AddHex(lines, label: $"HSEngine.HPtoHXs_{tag}_{Decrement(k)}", value: small[k]);
                }
            }
        }

        for (int i = 0; i < s_values.Length; i++)
        {
            AddNumber(lines, label: $"HSEngine.HXtoV_extreme_{Decrement(i)}", value: HexGeometry.HexToV(s_values[i], -1));
            AddNumber(lines, label: $"HSEngine.HXtoH_extreme_{Decrement(i)}", value: HexGeometry.HexToH(s_values[i], 0));
            (int x, int y) = HexGeometry.PixelToHex(s_values[i], vertical: s_values[i]);
            AddNumber(lines, label: $"HSEngine.HPtoHX_extreme_X_{Decrement(i)}", value: x);
            AddNumber(lines, label: $"HSEngine.HPtoHX_extreme_Y_{Decrement(i)}", value: y);
        }

        return lines;
    }

    private static List<string> WalkLines()
    {
        List<string> lines = [];
        for (int a = -1; a <= 1; a++)
        {
            for (int b = -1; b <= 1; b++)
            {
                HexNumberWalkData walk = new()
                {
                    CenterX = a,
                    CenterY = b
                };
                for (int i = 0; i < 80; i++)
                {
                    walk.Advance();
                    string tag = $"{Decrement(a)}_{Decrement(b)}_{Decrement(i)}";
                    AddNumber(lines, label: $"HSEngine.WalkToNextHN_X_{tag}", value: walk.X);
                    AddNumber(lines, label: $"HSEngine.WalkToNextHN_Y_{tag}", value: walk.Y);
                    AddNumber(lines, label: $"HSEngine.WalkToNextHN_side_{tag}", value: walk.Side);
                    AddNumber(lines, label: $"HSEngine.WalkToNextHN_step_{tag}", value: walk.Step);
                    AddNumber(lines, label: $"HSEngine.WalkToNextHN_radius_{tag}", value: walk.Radius);
                    AddNumber(lines, label: $"HSEngine.WalkToNextHN_HN_{tag}", value: walk.HexNumber);
                }
            }
        }

        return lines;
    }

    // Sixteen bytes so the triple-byte fill lands on the same ints the recording reads.
    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct TripleByteSlot(int A, int B, int C, int D);

    private static void FillA5<T>(Span<T> items) where T : unmanaged => MemoryMarshal.AsBytes(items).Fill(0xA5);

    private static void AddNumber(List<string> lines, string label, int value) => lines.Add($"{label} {Decrement(value)}");

    private static void AddHex(List<string> lines, string label, int value) => lines.Add($"{label} {unchecked((uint)value):X8}");

    private static void AddText(List<string> lines, string label, string value) => lines.Add($"{label} {value}");

    private static string Decrement(int value) => value.ToString(CultureInfo.InvariantCulture);
}
