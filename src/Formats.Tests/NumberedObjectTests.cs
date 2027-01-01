using Aow.Formats.Json;
using Aow.Formats.Schema;
using Aow.Formats.Tree;
using Aow.Rtl;

namespace Aow.Formats.Tests;

/// <summary>
/// The names of the numbered objects of a game, the tables keyed by them, the pool of the battles
/// and the ids of copies (own-formats.md 2.3).
/// </summary>
public sealed class NumberedObjectTests
{
    private const string TwoReports = """
        {"Events":[{"$class":"CombatEventLog","Player":"Player[1]","Logbook":"CombatLogbook[1]"},{"$class":"CombatEventLog","Player":"Player[2]","Logbook":"CombatLogbook[1]"},{"$class":"CombatEventLog","Logbook":"CombatLogbook[2]"}],"CombatLogbooks":{"CombatLogbook[1]":{"InitialData":{"Attacker":"CombatPlayer[1]","Defender":"CombatPlayer[0]"},"FinalData":{"Attacker":"CombatPlayer[0]","Defender":"CombatPlayer[0]"}},"CombatLogbook[2]":{"InitialData":{"Attacker":"CombatPlayer[0]","Defender":"CombatPlayer[2]","Players":{"CombatPlayer[0]":{"Player":"Player[2]"},"CombatPlayer[1]":{"$class":"TacticalBattlePlayer","Player":"Player[1]"}}},"FinalData":{"Attacker":"CombatPlayer[0]","Defender":"CombatPlayer[0]"}}}}
        """;

    private static SchemaClass Class(string name) => FormatSchema.Current.Get(name);

    private static ObjectNode Read(string className, string json)
        => DocumentBackend.Read((JsonObject)JsonReader.Parse(json), schemaClass: Class(className), schema: FormatSchema.Current, engine: "game");

    private static string Write(string className, ObjectNode node)
        => JsonWriter.ToMinimalText(DocumentBackend.Write(node, schemaClass: Class(className), schema: FormatSchema.Current, engine: "game"));

    private static FormatDiagnostic Refusal(string className, string json)
        => Assert.Throws<ConversionException>(() => Read(className, json)).Diagnostic;

    private static ObjectNode Child(ObjectNode node, string list, int position)
        => ((ChildListNode)((ObjectNode)node.Find(list)!).Find("Children")!).Children[position];

    private static ObjectNode InitialData(ObjectNode events, int position) => (ObjectNode)((ObjectNode)Child(events, list: "Events", position).Find("Logbook")!).Find("InitialData")!;

    [Theory]
    [InlineData("PassiveAIGroup", """{"Id":"AIGroup[4]","Leader":"Unit[7]","Player":"Player[2]"}""")]
    [InlineData("ArmyId", """{"Units":["Unit[3]","None","Unit[1]"]}""")]
    [InlineData("FlagEvent", """{"Kind":"Surface.Sign","TriggerPlayers":["Player[1]","Player[12]"]}""")]
    [InlineData("FlagEvent", """{"Kind":"Surface.Sign","TriggerPlayers":["Player[1]","Player[31]","Player[32]"]}""")]
    [InlineData("ArmyView", """{"UnitConcealment":[["Player[2]"],[],[],[],[],[],[],[]],"ConcealedForPlayers":["Player[1]","Player[3]"]}""")]
    [InlineData("HealingTokenEvent", """{"Source":"Unit[4]","Target":"Unit[9]"}""")]
    [InlineData("DispelMagicAbilityTokenEvent", """{"Source":"Unit[4]"}""")]
    [InlineData("CombatFlowControlTokenEvent", """{"Player":"Player[3]"}""")]
    [InlineData("HeroUpdateTokenEvent", """{"$case":"PlaceItem","Unit":"Unit[5]","Item":"Item[8]","Position":"Attack"}""")]
    [InlineData("HeroUpdateTokenEvent", """{"$case":"PlaceItem","Unit":"Unit[5]","Item":"Item[8]","Position":"Ground"}""")]
    [InlineData("HeroUpdateTokenEvent", """{"$case":"SwapItem","Unit":"Unit[5]","Item":"Item[8]","OtherItem":"Item[2]"}""")]
    [InlineData("HeroUpdateTokenEvent", """{"$case":"PlaceItem","Unit":"Unit[5]","Item":"Item[0]","Position":"Inventory1"}""")]
    [InlineData("HeroUpdateTokenEvent", """{"$case":"SwapItem","Unit":"Unit[5]","Item":"Item[0]","OtherItem":"Item[2]"}""")]
    [InlineData("HeroUpdateTokenEvent", """{"$case":"SwapItem","Unit":"Unit[5]","Item":"Item[8]","OtherItem":"Item[0]"}""")]
    [InlineData("ItemTokenEvent", """{"Item":"Item[0]","Hero":"Unit[5]"}""")]
    [InlineData("ItemExplorationSiteEventLog", """{"Items":["Item[0]","Item[4]"]}""")]
    [InlineData("ArmyView", """{"Units":[{"$class":"Hero","Kind":"Human.Hero","Of":"Unit[3]","Inventory":[{"$class":"Item","Place":1,"Of":"Item[0]"}]}]}""")]
    [InlineData("HeroUpdateTokenEvent", """{"$case":"StartCasting","Unit":"Unit[5]","Spell":"BirdsView"}""")]
    [InlineData("HeroUpdateTokenEvent", """{"$case":"CancelCasting","Unit":"Unit[5]"}""")]
    [InlineData("HeroUpdateTokenEvent", """{"$case":"Unknown","Unit":"Unit[5]","Mode":9,"ItemId":3,"Parameter":2}""")]
    [InlineData("HeroUpdateTokenEvent", """{"$case":"Unknown","Unit":"Unit[5]"}""")]
    [InlineData("CampaignTransferSettings", """{"Items":[{"$class":"Item","Owner":"Unit[260]"},{"$class":"Item","Owner":"None"}],"Leader":{"$class":"Leader","Kind":"Human.Leader","Of":"Unit[260]","SpherePicksMax":5}}""")]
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
    [InlineData("PassiveAIGroup", """{"Leader":"Unit[+5]"}""", Codes.UnknownName, "root.Leader")]
    [InlineData("PassiveAIGroup", """{"Leader":"Unit[05]"}""", Codes.UnknownName, "root.Leader")]
    [InlineData("FlagEvent", """{"Kind":"Surface.Sign","TriggerPlayers":4095}""", Codes.Type, "root.TriggerPlayers")]
    [InlineData("ArmyView", """{"ConcealedForPlayers":["Player[33]"]}""", Codes.Range, "root.ConcealedForPlayers[0]")]
    [InlineData("ArmyView", """{"UnitConcealment":[[],3,[],[],[],[],[],[]]}""", Codes.Type, "root.UnitConcealment[0]")]
    [InlineData("CombatParty", "{}", Codes.MissingMember, "root.CombatPlayer")]
    [InlineData("ItemTokenEvent", """{"Hero":"Unit[5]"}""", Codes.MissingMember, "root.Item")]
    [InlineData("HeroUpdateTokenEvent", """{"$case":"PlaceItem","Position":"Attack"}""", Codes.MissingMember, "root")]
    [InlineData("HeroUpdateTokenEvent", """{"$case":"SwapItem","Item":"Item[8]"}""", Codes.MissingMember, "root")]
    [InlineData("ItemControl", """{"Items":[{"$class":"Item"}]}""", Codes.MissingMember, "root.Items[0].Id")]
    [InlineData("ArmyView", """{"Units":[{"$class":"Hero","Kind":"Human.Hero","Of":"Unit[3]","Inventory":[{"Place":1,"$class":"Item"}]}]}""", Codes.MissingMember, "root.Units[0].Inventory[0].Of")]
    [InlineData("NewCombatTurnCombatAction", "{}", Codes.MissingMember, "root.CombatPlayer")]
    [InlineData("HeroUpdateTokenEvent", """{"$case":"PlaceItem","Item":"Item[8]"}""", Codes.MissingMember, "root")]
    [InlineData("HeroUpdateTokenEvent", """{"$case":"StartCasting","Item":"Item[8]","Spell":"BirdsView"}""", Codes.UnknownMember, "root.Item")]
    [InlineData("HeroUpdateTokenEvent", """{"$case":"Unknown","Mode":1}""", Codes.Case, "root.Mode")]
    [InlineData("CampaignTransferSettings", """{"Items":[{"$class":"Item","Of":"Item[260]"}]}""", Codes.UnknownMember, "root.Items[0].Of")]
    [InlineData("CampaignTransferSettings", """{"Items":[{"$class":"Item","Owner":"Item[260]"}]}""", Codes.UnknownName, "root.Items[0].Owner")]
    [InlineData("ArmyView", """{"Units":[{"$class":"Hero","Kind":"Human.Hero","Of":"Unit[3]","Inventory":[{"Place":1,"$class":"Item","Owner":"Unit[3]"}]}]}""", Codes.UnknownMember, "root.Units[0].Inventory[0].Owner")]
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

    /// <summary>
    /// The original opens a map with a doubled number and gives the later object a free one. So does
    /// the game, and the reader names both places in the log. A copy names the object that it shows.
    /// </summary>
    [Fact]
    public void TwoLivingObjectsWithOneNumberAreInTheLog()
    {
        const string units = """{"Units":[{"$class":"Unit","Id":"Unit[3]","Kind":"Human.Archer"},{"$class":"Unit","Id":"Unit[ID]","Kind":"Human.Archer"}]}""";
        Assert.Equal(units.Replace("[ID]", "[4]"), Write("Army", node: Read("Army", json: units.Replace("[ID]", "[4]"))));
        string copies = units.Replace("\"Id\"", "\"Of\"").Replace("[ID]", "[3]");
        using CollectingLoggerFactory logs = new();
        using (RtlHost.IsolateLoggerFactory(logs))
        {
            Assert.Equal(copies, Write("ArmyView", node: Read("ArmyView", json: copies)));
            Assert.Empty(logs.Entries);
            string twice = units.Replace("[ID]", "[3]");
            Assert.Equal(twice, Write("Army", node: Read("Army", json: twice)));
        }

        Assert.Equal("Unit[3] stands twice, at root.Units[0].Id and at root.Units[1].Id.", Assert.Single(logs.Entries).Text);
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

    /// <summary>The first item of a map has the number 0. The original leaves the zero out, and the document has it as each other number.</summary>
    [Fact]
    public void TheItemWithTheNumber0StandsAsEachOther()
    {
        const string items = """{"Items":[{"$class":"Item","Id":"Item[0]"},{"$class":"Item","Id":"Item[ID]"}]}""";
        ObjectNode control = Read("ItemControl", json: items.Replace("[ID]", "[2]"));
        Assert.Equal(items.Replace("[ID]", "[2]"), Write("ItemControl", node: control));
        using CollectingLoggerFactory logs = new();
        using (RtlHost.IsolateLoggerFactory(logs))
        {
            _ = Read("ItemControl", json: items.Replace("[ID]", "[2]"));
            Assert.Empty(logs.Entries);
            _ = Read("ItemControl", json: items.Replace("[ID]", "[0]"));
        }

        Assert.Equal("Item[0] stands twice, at root.Items[0].Id and at root.Items[1].Id.", Assert.Single(logs.Entries).Text);

        ObjectNode use = Read("ItemTokenEvent", json: """{"Item":"Item[0]"}""");
        Assert.Null(use.Find("ItemId"));
        ObjectNode swap = Read("HeroUpdateTokenEvent", json: """{"$case":"SwapItem","Item":"Item[0]","OtherItem":"Item[0]"}""");
        Assert.Equal((null, null), (swap.Find("ItemId"), swap.Find("Parameter")));
    }

    /// <summary>The game finds an entry of a library by its number there, so the entries need no number of a map and share one.</summary>
    [Theory]
    [InlineData("ItemLibrary", """{"Name":"Mine","Items":[{"$class":"Item","Name":"Sword"},{"$class":"Item","Name":"Shield"},{"$class":"Item","Name":"Ring","Id":"Item[7]"},{"$class":"Item","Name":"Boots","Id":"Item[7]"}]}""")]
    [InlineData("HeroLibrary", """{"LibraryName":"Mine","Heroes":[{"$class":"Hero","Kind":"Human.Hero","Worn":{"Attack":{"$class":"Item"},"Head":{"$class":"Item"}}}]}""")]
    public void AnEntryOfALibraryNeedsNoNumber(string className, string json)
    {
        using CollectingLoggerFactory logs = new();
        using (RtlHost.IsolateLoggerFactory(logs))
        {
            Assert.Equal(json, Write(className, node: Read(className, json)));
        }

        Assert.Empty(logs.Entries);
    }
}
