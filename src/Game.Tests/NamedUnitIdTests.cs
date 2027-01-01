using Aow.Formats;
using Aow.Formats.Original;
using Aow.Formats.Schema;
using Aow.Formats.Tree;
using Aow.Game.Units;
using Aow.Game.World.Map;

namespace Aow.Game.Tests;

/// <summary>
/// The load of an original file steps the counter of the unit ids past every id that the file names, of a
/// dead unit too (issue 711, deviations.md section 276).
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class NamedUnitIdTests
{
    private const int DeadUnit = 50;

    private static readonly FormatSchema s_schema = FormatSchema.Current;

    /// <summary>Every member of the original format that holds ids of units.</summary>
    public static TheoryData<string> Members() => [.. s_members];

    private static readonly string[] s_members =
    [
        "AIGroup.LeaderId",
        "AIGroup.TransporterId",
        "ArenaTokenEvent.UnitIds",
        "ArmyId.UnitIds",
        "ArmyInfoEventLog.SelectedUnits",
        "ConstructStructureTokenEvent.UnitId",
        "DisbandUnitTokenEvent.UnitId",
        "DispelMagicAbilityTokenEvent.SourceId",
        "DispelMagicAbilityTokenEvent.TargetId",
        "HealingTokenEvent.SourceId",
        "HealingTokenEvent.TargetId",
        "HeroEmergeEventLog.UnitId",
        "HeroUpdateTokenEvent.UnitId",
        "HeroUpgradeEventLog.UnitId",
        "HeroUpgradeTokenEvent.UnitId",
        "HuntAIGroup.TargetUnitIds",
        "ItemTokenEvent.HeroId",
        "JoinEventLog.FirstUnitId",
        "JoinEventLog.SelectedUnits",
        "JoinEventLog.UnitIds",
        "MoveArmyTokenEvent.UnitIds",
        "Player.EmergingHeroId",
        "SpellCastEventLog.UnitId",
        "SpellTokenEvent.EventSourceId",
        "StructureTokenEvent.Param",
        "Troop.UnitId",
        "UnitEnchantment.UnitId",
        "UnitSpellTokenEvent.TargetUnitIds",
    ];

    [Theory]
    [MemberData(nameof(Members))]
    public void EachMemberThatNamesAUnitCounts(string name)
    {
        string[] parts = name.Split('.');
        ObjectNode node = new(parts[0], slot: 0);
        if (name == "StructureTokenEvent.Param")
        {
            // Only the order to rebuild names a unit there.
            node.Add("Action", new IntegerNode(4, signed: true, value: -2));
        }

        node.Add(parts[1], NodeOf(s_schema.Get(parts[0]).PropertyByName(parts[1])!));
        Assert.Equal(DeadUnit, Highest(node, limit: 1_000));
        // A number above the limit is no id that the game gives.
        Assert.Equal(0, Highest(node, limit: DeadUnit - 1));
    }

    // A new member with ids of units needs a line in the list above.
    [Fact]
    public void TheListHasEveryMemberOfTheSchema()
    {
        IEnumerable<string> declared = s_schema.Classes
            .SelectMany(static schemaClass => schemaClass.Properties)
            .Where(static property => property.Names?.Kind == "Unit" && !property.IsPortOnly)
            .Select(static property => property.ToString())
            .Distinct();
        Assert.Empty(declared.Except(s_members));
    }

    // The hero that is about to appear died, and the counter of the original stands below its id.
    [InstalledManifestTheory(playedSave: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void ALoadedGameDoesNotGiveTheIdOfADeadUnitAgain(bool emulate)
    {
        using EmulatedOriginalBugs emulation = new(isOn: emulate);
        using InvariantFlowTests.InstalledSession session = new();
        (ObjectNode root, string className) = LevelRenumberingTests.ReadMap(InstalledSave.Save);
        ObjectNode control = (ObjectNode)root.Find("UnitControl")!;
        int counter = (int)((IntegerNode)control.Find("NextUnitId")!).Value;
        int dead = counter + 7;
        ObjectNode player = ((ChildListNode)((ObjectNode)root.Find("Players")!).Find("Children")!).Children[1];
        TreeValue hero = new IntegerNode(4, signed: true, value: dead);
        if (player.Find("EmergingHeroId") is null)
        {
            player.Add("EmergingHeroId", hero);
        }
        else
        {
            player.Replace("EmergingHeroId", hero);
        }

        string saved = Path.Combine(InstalledSave.Root, "Save", "deadhero.asg");
        using (Stream stream = RtlHost.Files.Open(saved, mode: FileOpenMode.Create))
        {
            stream.Write(LevelRenumberingTests.File(root, className));
        }

        _ = session.Engine.LoadHsm(saved, edit: false, progress: null!, profile: GameProfile.WorldMap);
        StrategicMap map = (StrategicMap)session.Engine.HexSpriteMap!;
        map.Activate();
        using Unit next = new(null) { Holder = session.Engine, UnitId = -1 };
        map.UnitControl.RegisterUnit(next);
        map.UnitControl.UnregisterUnit(next);
        Assert.Equal(!emulate, actual: next.UnitId > dead);
    }

    private static int Highest(ObjectNode node, int limit)
    {
        ObjectNode map = new(className: null, slot: null);
        map.Add("Children", new ChildListNode([node]));
        return GameBoundary.HighestUnitId(new GameFileTree(map, ClassName: "StrategicMap", ClassId: 0, Own: false), limit);
    }

    private static TreeValue NodeOf(SchemaProperty property) => property.Codec switch
    {
        IntegerCodec integer => integer.Node(DeadUnit),
        RunListCodec list => new DefaultListNode(list.Width, defaultValue: -1, items: [DeadUnit]),
        _ when property.ToString().EndsWith("SelectedUnits", comparisonType: StringComparison.Ordinal) => new UnitSelectionNode(false, items: [DeadUnit]),
        _ => throw new NotSupportedException($"{property}: {property.Codec.GetType().Name}"),
    };
}
