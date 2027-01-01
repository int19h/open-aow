using Aow.Formats.Json;
using Aow.Formats.Schema;
using Aow.Formats.Tree;

namespace Aow.Formats.Tests;

/// <summary>
/// The form of a document against the terms of the original (own-formats.md 2.3 and 2.4): places,
/// slots, defaults and the residue in $original. The tree stays in the terms of the original.
/// </summary>
public sealed class DocumentFormTests
{
    private static ObjectNode Read(string className, string json)
        => DocumentBackend.Read((JsonObject)JsonReader.Parse(json), schemaClass: FormatSchema.Current.Get(className), schema: FormatSchema.Current, engine: "game");

    private static string Write(string className, ObjectNode node)
        => JsonWriter.ToMinimalText(DocumentBackend.Write(node, schemaClass: FormatSchema.Current.Get(className), schema: FormatSchema.Current, engine: "game"));

    private static string Again(string className, string json)
    {
        ObjectNode node = Read(className, json);
        byte[] image = OriginalBackend.Write(node, schemaClass: FormatSchema.Current.Get(className), schema: FormatSchema.Current, engine: "game");
        ObjectNode stored = OriginalBackend.Read(image, schemaClass: FormatSchema.Current.Get(className), schema: FormatSchema.Current, engine: "game");
        Assert.Equal(Write(className, node), Write(className, node: stored));
        return Write(className, node);
    }

    // The first form is the one that a write gives, so it comes back unchanged.
    [Theory]
    [InlineData("""{"TargetLocation":[5,7,"Surface"]}""", 0x0705)]
    [InlineData("""{"TargetLocation":[5,7,"Underground"]}""", 0x1_0705)]
    [InlineData("""{"TargetLocation":[5,7,9]}""", 0x9_0705)]
    [InlineData("""{"TargetLocation":null}""", 0xFF_FFFF)]
    [InlineData("""{"TargetLocation":null,"$original":{"TargetLocation":-1}}""", -1)]
    [InlineData("{}", null)]
    [InlineData("""{"$original":{"TargetLocation":0}}""", 0)]
    public void APackedTargetIsAPlace(string json, int? stored)
    {
        Assert.Equal(json, Again("PassiveAIGroup", json));
        Assert.Equal(stored, (int?)((IntegerNode?)Read("PassiveAIGroup", json).Find("TargetLocation"))?.Value);
    }

    // The original stores no nil object and no empty list of ability data, so nothing says that they are absent.
    [Theory]
    [InlineData("""{"Id":"Unit[5]","Kind":"Human.Archer"}""", false)]
    [InlineData("""{"Id":"Unit[5]","Kind":"Human.Archer","$original":{"AbilityDataIds":[],"LegacyGroup":null}}""", true)]
    public void ADefaultThatTheOriginalLeavesOutIsResidueOnlyWhenItIsStored(string json, bool stored)
    {
        Assert.Equal(json, Again("Unit", json));
        ObjectNode unit = Read("Unit", json);
        Assert.Equal((stored, stored), actual: (unit.Find("AbilityDataIds") is not null, unit.Find("LegacyGroup") is not null));
    }

    // A raw integer, a child, a created child, a fixed array and a list. The original stores each of
    // them at its default.
    [Theory]
    [InlineData("PassiveAIGroup", "IndependentRelation", """{"IndependentRelation":"Human"NOTE}""")]
    [InlineData("Hero", "HeroItems", """{"Kind":"Human.Hero","Worn":{}NOTE}""")]
    [InlineData("CombatUnit", "Troop", """{"CombatPlayer":"CombatPlayer[0]","Troop":nullNOTE}""")]
    [InlineData("ArmyView", "MoraleValues", """{"MoraleValues":[]NOTE}""")]
    [InlineData("ArmyId", "UnitIds", """{"Units":[]NOTE}""")]
    [InlineData("GlobalMagicControl", "NextEnchantmentId", """{"NextEnchantmentId":1NOTE}""")]
    public void AMemberThatTheDocumentStatesIsNotAbsent(string className, string member, string json)
    {
        string note = $$"""
            ,"$original":{"$absent":["{{member}}"]}
            """;
        ObjectNode stated = Read(className, json: json.Replace("NOTE", note));
        Assert.NotNull(stated.Find(member));
        Assert.DoesNotContain("$absent", Write(className, node: stated), comparisonType: StringComparison.Ordinal);

        string documentName = member switch { "HeroItems" => "Worn", "UnitIds" => "Units", _ => member };
        JsonObject left = (JsonObject)JsonReader.Parse(json.Replace("NOTE", note));
        _ = left.Remove(documentName);
        ObjectNode absent = Read(className, json: JsonWriter.ToMinimalText(left));
        Assert.Null(absent.Find(member));
        Assert.Equal(JsonWriter.ToMinimalText(left), Write(className, node: absent));
    }

    // The original stores no empty list of these members, and a tree that holds one with another
    // value for a missing item keeps that value.
    [Fact]
    public void AnUnusualDefaultOfAnEmptyListThatTheOriginalLeavesOutIsKept()
    {
        const string jsonText = """{"Kind":"Human.Archer","$original":{"AbilityDataIds":{"default":7}}}""";
        Assert.Equal(jsonText, Again("Unit", json: jsonText));
        Assert.Equal(7, ((DefaultListNode)Read("Unit", json: jsonText).Find("AbilityDataIds")!).Default);
    }

    [Fact]
    public void TheResidueOfAPlaceThatAPersonMovedIsLeft()
        => Assert.Equal("""{"TargetLocation":[1,2,"Surface"]}""", Again("PassiveAIGroup", json: """{"TargetLocation":[1,2],"$original":{"TargetLocation":-1}}"""));

    [Theory]
    [InlineData("""{"TargetLocation":[5]}""", Codes.Type, "root.TargetLocation")]
    [InlineData("""{"TargetLocation":[5,"7"]}""", Codes.Type, "root.TargetLocation[1]")]
    [InlineData("""{"TargetLocation":[5,7,"Cellar"]}""", Codes.Type, "root.TargetLocation[2]")]
    [InlineData("""{"TargetLocation":[5,256]}""", Codes.Range, "root.TargetLocation")]
    [InlineData("""{"TargetLocation":{"X":5,"Y":7}}""", Codes.Type, "root.TargetLocation")]
    [InlineData("""{"$original":{"Target":1}}""", Codes.UnknownMember, "root.$original.Target")]
    [InlineData("""{"$original":{"$absent":["Target"]}}""", Codes.UnknownMember, "root.$original.$absent[0]")]
    [InlineData("""{"$original":{"$absent":"Player"}}""", Codes.Type, "root.$original.$absent")]
    [InlineData("""{"$original":{"$slott":1}}""", Codes.ReservedMember, "root.$original.$slott")]
    [InlineData("""{"$slot":1}""", Codes.ReservedMember, "root.$slot")]
    [InlineData("""{"$absent":[]}""", Codes.ReservedMember, "root.$absent")]
    public void AMalformedPlaceOrResidueIsRefusedWithItsPath(string json, string code, string path)
    {
        ConversionException error = Assert.Throws<ConversionException>(() => Read("PassiveAIGroup", json));
        Assert.Equal((code, path), (error.Diagnostic.Code, error.Diagnostic.Path));
    }

    // The bag names a place from 1, the worn items their part of the body, a player has the number
    // of its position, and a map holds its levels without a list around them.
    [Theory]
    [InlineData("Hero", "Inventory", """[{"$class":"Item","Place":1,"Id":"Item[3]"},{"$class":"Item","Place":9,"Id":"Item[4]"}]""", new[] { 0, 8 })]
    [InlineData("Hero", "Worn", """{"Attack":{"$class":"Item","Id":"Item[3]"},"RightRing":{"$class":"Item","Id":"Item[4]"}}""", new[] { 0, 5 })]
    [InlineData("StrategicMap", "Players", """{"Player[0]":{"Race":"Human","LeaderSetup":{"Kind":"Human.Hero","SpherePicksMax":2},"MagicControl":{"ResearchPercentage":40}},"Player[1]":{"Race":"Human","LeaderSetup":{"Kind":"Human.Hero","SpherePicksMax":3},"MagicControl":{"ResearchPercentage":50}}}""", new[] { 0, 1 })]
    [InlineData("StrategicMap", "Map", """{"Width":3}""", new[] { 6 })]
    [InlineData("StrategicMap", "Map", """[{},{}]""", new[] { 6, 7 })]
    [InlineData("StrategicMap", "Map", """[{},{"$original":{"$slot":9}}]""", new[] { 6, 9 })]
    [InlineData("GamePack", "UnitResources", """[{"$class":"UnitResource"},{"$class":"UnitResource"}]""", new[] { 0, 1 })]
    [InlineData("GamePack", "UnitResources", """[{"$class":"UnitResource","$original":{"$slot":2}}]""", new[] { 2 })]
    public void AListNamesItsSlots(string className, string member, string json, int[] slots)
    {
        string kind = className == "Hero" ? "\"Kind\":\"Human.Hero\"," : "";
        string document = $$"""{{{kind}}"{{member}}":{{json}}}""";
        ObjectNode node = Read(className, json: document);
        string written = Write(className, node);
        Assert.Equal(((JsonObject)JsonReader.Parse(document))[member] is { } expected ? JsonWriter.ToMinimalText(expected) : null,
            JsonWriter.ToMinimalText(((JsonObject)JsonReader.Parse(written))[member]!));
        string stored = member == "Worn" ? "HeroItems" : member;
        TreeValue list = member == "Map" ? node.Find("Children")! : node.Find(stored)!;
        ChildListNode children = list as ChildListNode ?? (ChildListNode)((ObjectNode)list).Find("Children")!;
        Assert.Equal(slots, children.Children.Select(static child => child.Slot ?? -1));
    }

    [Fact]
    public void TheOrderOfNamedItemsMeansNothing()
    {
        ObjectNode hero = Read("Hero", json: """{"Kind":"Human.Hero","Worn":{"RightRing":{"$class":"Item","Id":"Item[4]"},"Attack":{"$class":"Item","Id":"Item[3]"}}}""");
        Assert.Equal([0, 5], ((ChildListNode)((ObjectNode)hero.Find("HeroItems")!).Find("Children")!).Children.Select(static child => child.Slot ?? -1));
        Assert.Equal("""{"Kind":"Human.Hero","Worn":{"Attack":{"$class":"Item","Id":"Item[3]"},"RightRing":{"$class":"Item","Id":"Item[4]"}}}""", Write("Hero", node: hero));
    }

    // A person deletes a place or writes another one, and the stored form of the old place goes with it.
    [Theory]
    [InlineData("PassiveAIGroup", """{"TargetLocation":null,"$original":{"TargetLocation":-2139062144}}""", null)]
    [InlineData("PassiveAIGroup", """{"$original":{"TargetLocation":-2139062144}}""", "{}")]
    [InlineData("PassiveAIGroup", """{"$original":{"TargetLocation":0}}""", null)]
    [InlineData("PassiveAIGroup", """{"TargetLocation":null,"$original":{"TargetLocation":0}}""", """{"TargetLocation":null}""")]
    [InlineData("PassiveAIGroup", """{"TargetLocation":[5,7,"Surface"],"$original":{"TargetLocation":0}}""", """{"TargetLocation":[5,7,"Surface"]}""")]
    [InlineData("Army", """{"Location":[0,7,"Surface"],"$original":{"Location":{"X":0,"Y":7}}}""", null)]
    [InlineData("Army", """{"$original":{"Location":{"X":0,"Y":7}}}""", "{}")]
    [InlineData("Army", """{"$original":{"Location":{"X":-1,"Y":7}}}""", null)]
    public void TheResidueOfAPlaceCountsOnlyWhileItSaysTheSame(string className, string json, string? expected)
        => Assert.Equal(expected ?? json, Again(className, json));

    [Theory]
    [InlineData("Hero", """{"Kind":"Human.Hero","Inventory":[{"$class":"Item"}]}""", Codes.MissingMember, "root.Inventory[0]")]
    [InlineData("Hero", """{"Kind":"Human.Hero","Inventory":[{"$class":"Item","Place":0}]}""", Codes.Range, "root.Inventory[0].Place")]
    [InlineData("Hero", """{"Kind":"Human.Hero","Inventory":[{"$class":"Item","Place":10}]}""", Codes.Range, "root.Inventory[0].Place")]
    [InlineData("Hero", """{"Kind":"Human.Hero","Inventory":[{"$class":"Item","Place":2},{"$class":"Item","Place":2}]}""", Codes.Slot, "root.Inventory[1]")]
    [InlineData("StrategicMap", """{"Players":{"Player[0]":{"Race":"Human","LeaderSetup":{"Kind":"Human.Hero"}},"Player[1]":{"Race":"Elf","LeaderSetup":{"Kind":"Human.Hero"},"PlayerIndex":1}}}""", Codes.Computed, "root.Players.Player[1].PlayerIndex")]
    [InlineData("GamePack", """{"UnitResources":[{"$class":"UnitResource","$slot":2}]}""", Codes.ReservedMember, "root.UnitResources[0].$slot")]
    [InlineData("GamePack", """{"UnitResources":{"Children":[]}}""", Codes.Type, "root.UnitResources")]
    public void AWrongSlotIsRefusedWithItsPath(string className, string json, string code, string path)
    {
        ConversionException error = Assert.Throws<ConversionException>(() => Read(className, json));
        Assert.Equal((code, path), (error.Diagnostic.Code, error.Diagnostic.Path));
    }

    // Slots of the residue that no longer fit after an edit are left, and the positions count.
    [Fact]
    public void ResidueSlotsThatCollideAreLeft()
        => Assert.Equal("""{"UnitResources":[{"$class":"UnitResource"},{"$class":"UnitResource"}]}""",
            Write("GamePack", node: Read("GamePack", json: """{"UnitResources":[{"$class":"UnitResource","$original":{"$slot":2}},{"$class":"UnitResource","$original":{"$slot":2}}]}""")));

    // The original leaves out a TransporterId of -1 itself and always stores an IndependentRelation.
    [Fact]
    public void AMemberAtItsDefaultIsLeftOutAndAnAbsentOneIsNamed()
    {
        Assert.Equal("{}", Again("PassiveAIGroup", json: """{"Id":"AIGroup[0]","Transporter":"None","Player":"Player[0]"}"""));
        ObjectNode stored = Read("PassiveAIGroup", json: "{}");
        Assert.Null(stored.Find("TransporterId"));
        ObjectNode absent = Read("PassiveAIGroup", json: """{"$original":{"$absent":["IndependentRelation"]}}""");
        Assert.Null(absent.Find("IndependentRelation"));
        Assert.NotNull(stored.Find("IndependentRelation"));
        Assert.Equal("""{"$original":{"$absent":["IndependentRelation"]}}""", Write("PassiveAIGroup", node: absent));

        // A person sets the member. The note about the original then no longer holds.
        Assert.Equal("""{"IndependentRelation":"Frostling"}""", Again("PassiveAIGroup", json: """{"IndependentRelation":"Frostling","$original":{"$absent":["IndependentRelation"]}}"""));
    }

    // A level gives its number to the places below it.
    [Fact]
    public void APlaceBelowALevelLeavesOutTheLevel()
    {
        const string levelText = """{"Width":1,"Height":1,"HexLevel":1,"Things":[{"$class":"ArmyHexSprite","At":[0,0],"Army":{"Destination":@}}]}""";
        string own = levelText.Replace("@", "[4,5]");
        Assert.Equal(own, Write("MapLevel", node: Read("MapLevel", json: own)));
        Assert.Equal(own, Write("MapLevel", node: Read("MapLevel", json: levelText.Replace("@", """[4,5,"Underground"]"""))));
        string other = levelText.Replace("@", """[4,5,"Surface"]""");
        Assert.Equal(other, Write("MapLevel", node: Read("MapLevel", json: other)));
    }
}
