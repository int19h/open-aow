using Aow.Formats.Json;
using Aow.Formats.Schema;
using Aow.Formats.Tree;

namespace Aow.Formats.Tests;

/// <summary>
/// The names of the numbered objects of a game, the tables keyed by them, the pool of the battles
/// and the ids of copies (own-formats.md 2.3).
/// </summary>
public sealed class NumberedObjectTests
{
    private const string TwoReports = """
        {"Events":[{"$class":"CombatEventLog","Player":"Player[1]","Logbook":"CombatLogbook[1]"},{"$class":"CombatEventLog","Player":"Player[2]","Logbook":"CombatLogbook[1]"},{"$class":"CombatEventLog","Logbook":"CombatLogbook[2]"}],"CombatLogbooks":{"CombatLogbook[1]":{"InitialData":{"Attacker":"CombatPlayer[1]"}},"CombatLogbook[2]":{"InitialData":{"Attacker":"CombatPlayer[2]"}}}}
        """;

    private static SchemaClass Class(string name) => FormatSchema.Current.Get(name);

    private static ObjectNode Read(string className, string json)
        => DocumentBackend.Read((JsonObject)JsonReader.Parse(json), classValue: Class(className), schema: FormatSchema.Current, engine: "game");

    private static string Write(string className, ObjectNode node)
        => JsonWriter.ToMinimalText(DocumentBackend.Write(node, classValue: Class(className), schema: FormatSchema.Current, engine: "game"));

    private static FormatDiagnostic Refusal(string className, string json)
        => Assert.Throws<ConversionException>(() => Read(className, json)).Diagnostic;

    private static ObjectNode Child(ObjectNode node, string list, int position)
        => ((ChildListNode)((ObjectNode)node.Find(list)!).Find("Children")!).Children[position];

    private static ObjectNode InitialData(ObjectNode events, int position) => (ObjectNode)((ObjectNode)Child(events, list: "Events", position).Find("Logbook")!).Find("InitialData")!;

    [Theory]
    [InlineData("PassiveAIGroup", """{"Id":"AIGroup[4]","Leader":"Unit[7]","Player":"Player[2]"}""")]
    [InlineData("ArmyId", """{"Units":["Unit[3]","None","Unit[1]"]}""")]
    [InlineData("FlagEvent", """{"Kind":"Surface.Sign","TriggerPlayers":["Player[1]","Player[12]"]}""")]
    [InlineData("FlagEvent", """{"Kind":"Surface.Sign","TriggerPlayers":-1}""")]
    [InlineData("ArmyView", """{"UnitConcealment":[["Player[2]"],[],[],[],[],[],[],[]],"ConcealedForPlayers":["Player[1]","Player[3]"]}""")]
    [InlineData("Race", """{"PlayerRelations":{"Player[1]":0,"Player[2]":-5}}""")]
    [InlineData("PlayerDiplomaticRelations", """{"Relations":{"Player[2]":"War"},"History":{"Player[1]":{"Items":[{"Day":3}]},"Player[2]":{}}}""")]
    [InlineData("PlayerDiplomaticRelations", """{"Relations":{},"$original":{"Relations":{"count":2}}}""")]
    [InlineData("GlobalMagicControl", """{"NextEnchantmentId":4,"DoubleSphereManaCount":{"Life":3,"None":7}}""")]
    public void ANumberedObjectStandsAsItsName(string className, string json) => Assert.Equal(json, Write(className, node: Read(className, json)));

    /// <summary>The list of the history has no entry for the independents, so its first one is the first player.</summary>
    [Fact]
    public void TheKeyOfATableSaysThePositionInTheList()
    {
        ObjectNode relations = Read("PlayerDiplomaticRelations", json: """{"History":{"Player[2]":{},"Player[1]":{"Items":[{"Day":3}]}},"Relations":{"Player[2]":"War","Player[0]":"Peace"}}""");
        Assert.Equal([0L, 3L, 1L], ((DefaultListNode)relations.Find("Relations")!).Items);
        Assert.Equal(3, ((IntegerNode)((ChildListNode)Child(relations, list: "History", position: 0).Find("Children")!).Children[0].Find("Day")!).Value);
        Assert.Equal([0L, -5L], ((DefaultListNode)Read("Race", json: """{"PlayerRelations":{"Player[2]":-5,"Player[1]":0}}""").Find("PlayerRelations")!).Items);
    }

    [Theory]
    [InlineData("Race", """{"PlayerRelations":{"Player[2]":0}}""", Codes.MissingMember, "root.PlayerRelations")]
    [InlineData("Race", """{"PlayerRelations":{"Player[0]":0}}""", Codes.Range, "root.PlayerRelations.Player[0]")]
    [InlineData("Race", """{"PlayerRelations":[0]}""", Codes.Type, "root.PlayerRelations")]
    [InlineData("PlayerDiplomaticRelations", """{"Relations":{"player[2]":"War"}}""", Codes.UnknownName, "root.Relations.player[2]")]
    [InlineData("PlayerDiplomaticRelations", """{"History":{"Player[2]":{}}}""", Codes.Slot, "root.History.Player[2]")]
    [InlineData("PlayerDiplomaticRelations", """{"History":{"Player[0]":{}}}""", Codes.Range, "root.History.Player[0]")]
    [InlineData("PlayerDiplomaticRelations", """{"History":[{}]}""", Codes.Type, "root.History")]
    [InlineData("GlobalMagicControl", """{"DoubleSphereManaCount":{"Wood":3},"NextEnchantmentId":4}""", Codes.UnknownName, "root.DoubleSphereManaCount.Wood")]
    [InlineData("FlagEvent", """{"Kind":"Surface.Sign","TriggerPlayers":["Player[0]"]}""", Codes.Range, "root.TriggerPlayers[0]")]
    [InlineData("FlagEvent", """{"Kind":"Surface.Sign","TriggerPlayers":["Player[1]","Player[1]"]}""", Codes.Duplicate, "root.TriggerPlayers[1]")]
    [InlineData("PassiveAIGroup", """{"Leader":7}""", Codes.Type, "root.Leader")]
    [InlineData("PassiveAIGroup", """{"Leader":"Unit7"}""", Codes.UnknownName, "root.Leader")]
    [InlineData("PassiveAIGroup", """{"Leader":"Item[7]"}""", Codes.UnknownName, "root.Leader")]
    public void AWrongTableOrIdIsRefusedWithItsPlace(string className, string json, string code, string path)
    {
        FormatDiagnostic refusal = Refusal(className, json);
        Assert.Equal((code, path), (refusal.Code, refusal.Path));
    }

    [Fact]
    public void AWrongIdSaysTheForm() => Assert.Equal("\"Unit7\" is not a Unit. Write it as \"Unit[1]\".", Refusal("PassiveAIGroup", json: """{"Leader":"Unit7"}""").Message);

    /// <summary>
    /// Each player who saw a battle has a report with a logbook of its own, and equal ones stand once
    /// in the document. The reader makes an object for each report, so a change of one leaves the other.
    /// </summary>
    [Fact]
    public void TwoReportsWithOneLogbookHaveTheirOwnObjects()
    {
        ObjectNode events = Read("EventLogbook", json: TwoReports);
        ObjectNode first = InitialData(events, position: 0);
        ObjectNode second = InitialData(events, position: 1);
        Assert.NotSame(first, second);
        Assert.True(first.ValueEquals(second));
        Assert.Equal(TwoReports.TrimEnd(), Write("EventLogbook", node: events));

        IntegerNode attacker = (IntegerNode)first.Find("AttackerPlayer")!;
        _ = first.Remove("AttackerPlayer");
        first.Add("AttackerPlayer", new IntegerNode(attacker.Width, attacker.Signed, value: 3, attacker.Mapping));
        Assert.Equal(1, ((IntegerNode)second.Find("AttackerPlayer")!).Value);
        string changed = Write("EventLogbook", node: events);
        Assert.Contains("\"CombatLogbook[3]\"", changed, comparisonType: StringComparison.Ordinal);
        Assert.Equal(changed, Write("EventLogbook", node: Read("EventLogbook", json: changed)));
    }

    [Fact]
    public void AReportWithoutItsLogbookIsRefused()
    {
        FormatDiagnostic missing = Refusal("EventLogbook", json: TwoReports.Replace("\"Logbook\":\"CombatLogbook[2]\"", "\"Logbook\":\"CombatLogbook[9]\""));
        Assert.Equal((Codes.Reference, "root.Events[2].Logbook", "root.CombatLogbooks has no \"CombatLogbook[9]\"."), (missing.Code, missing.Path, missing.Message));
        Assert.Equal(Codes.Type, Refusal("EventLogbook", json: """{"Events":[{"$class":"CombatEventLog","Logbook":{}}]}""").Code);
        FormatDiagnostic wrongKey = Refusal("EventLogbook", json: """{"Events":[],"CombatLogbooks":{"Logbook[1]":{}}}""");
        Assert.Equal((Codes.UnknownMember, "root.CombatLogbooks.Logbook[1]"), (wrongKey.Code, wrongKey.Path));
        Assert.Equal((Codes.UnknownMember, "root.Events[0].CombatLogbooks"), Refusal("EventLogbook", json: """{"Events":[{"$class":"FlagMessageEventLog","CombatLogbooks":{}}]}""") is var inner ? (inner.Code, inner.Path) : default);
    }

    /// <summary>The game finds an object by its number, so no two of a kind have the same one. A copy names the object that it shows.</summary>
    [Fact]
    public void TwoLivingObjectsWithOneNumberAreRefused()
    {
        const string units = """{"Units":[{"$class":"Unit","Id":"Unit[3]","Kind":"Human.Archer"},{"$class":"Unit","Id":"Unit[ID]","Kind":"Human.Archer"}]}""";
        Assert.Equal(units.Replace("[ID]", "[4]"), Write("Army", node: Read("Army", json: units.Replace("[ID]", "[4]"))));
        FormatDiagnostic twice = Refusal("Army", json: units.Replace("[ID]", "[3]"));
        Assert.Equal((Codes.Duplicate, "root.Units[1].Id", "Unit[3] stands twice. The other one is root.Units[0].Id. Give this one a number that is free."), (twice.Code, twice.Path, twice.Message));

        string copies = units.Replace("\"Id\"", "\"Of\"").Replace("[ID]", "[3]");
        Assert.Equal(copies, Write("ArmyView", node: Read("ArmyView", json: copies)));
        FormatDiagnostic living = Refusal("Army", json: copies);
        Assert.Equal((Codes.UnknownMember, "root.Units[0].Of", "Only a copy has Of. Give this object its Id."), (living.Code, living.Path, living.Message));
        FormatDiagnostic copy = Refusal("ArmyView", json: units.Replace("[ID]", "[4]"));
        Assert.Equal((Codes.UnknownMember, "root.Units[0].Id", "A copy has Of in place of Id."), (copy.Code, copy.Path, copy.Message));
    }

    /// <summary>An object without a number has 0 or -1, and any count of objects can be without one.</summary>
    [Fact]
    public void ObjectsWithoutANumberAreNoDoubles()
    {
        const string units = """{"Units":[{"$class":"Unit","Id":"Unit[0]","Kind":"Human.Archer"},{"$class":"Unit","Id":"Unit[0]","Kind":"Human.Archer"},{"$class":"Unit","Kind":"Human.Archer"},{"$class":"Unit","Kind":"Human.Archer"}]}""";
        Assert.Equal(units, Write("Army", node: Read("Army", json: units)));
    }
}
