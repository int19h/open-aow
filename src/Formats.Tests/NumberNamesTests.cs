using Aow.Formats.Json;
using Aow.Formats.Schema;
using Aow.Formats.Tree;

namespace Aow.Formats.Tests;

/// <summary>
/// The names that a document has for the numbers of the original (own-formats.md 2.3, names of a
/// number). The tree has the numbers.
/// </summary>
public sealed class NumberNamesTests
{
    private static SchemaClass Class(string name) => FormatSchema.Current.Get(name);

    private static ObjectNode Read(string className, string json)
        => DocumentBackend.Read((JsonObject)JsonReader.Parse(json), schemaClass: Class(className), schema: FormatSchema.Current, engine: "game");

    private static string Write(string className, ObjectNode node)
        => JsonWriter.ToMinimalText(DocumentBackend.Write(node, schemaClass: Class(className), schema: FormatSchema.Current, engine: "game"));

    private static FormatDiagnostic Refusal(string className, string json)
        => Assert.Throws<ConversionException>(() => Read(className, json)).Diagnostic;

    [Theory]
    [InlineData("Hero", "Race", "Elf", 4)]
    [InlineData("Hero", "Race", "Race[77]", 77)]
    [InlineData("Hero", "FaceIndex", "WhiteBeardedHumanLeader", 1)]
    [InlineData("Hero", "FaceIndex", "Face[4]", 4)]
    [InlineData("CosmagicSurgeryEnchantment", "FaceIndex", "WhiteBeardedHumanLeader", 1)]
    [InlineData("Item", "ItemGraphicsIndex", "SwordOfDarkness", 1)]
    [InlineData("HeroResource", "UnitGraphicsResourceIndex", "HumanPriest", 1)]
    [InlineData("UnitProduction", "UnitIndex", "Human.Swordsman", 3)]
    [InlineData("UnitProduction", "UnitIndex", "UnitKind[64]", 64)]
    [InlineData("Hero", "CastingSpellId", "Hatred", 46)]
    [InlineData("City", "Race", "Random", -1)]
    [InlineData("City", "Race", "Race[-2]", -2)]
    [InlineData("City", "Race", "Ally1", -3)]
    [InlineData("City", "Race", "Ally2", -4)]
    [InlineData("City", "Race", "Ally3", -5)]
    [InlineData("PassiveAIGroup", "IndependentRelation", "Evil", -4)]
    [InlineData("CombatPlayer", "IndependentRelation", "Evil", 252)]
    [InlineData("City", "WallType", "Stone", 2)]
    [InlineData("City", "WallType", "Random", 3)]
    [InlineData("PatrolAIGroup", "PreviousHeading", "SouthWest", 5)]
    public void ANumberStandsAsItsName(string className, string member, string name, long number)
    {
        SchemaClass known = Class(className);
        string document = known.DocumentName(known.PropertyByName(member)!);
        string kind = className switch { "Hero" => "\"Kind\":\"Human.Hero\",", "City" => "\"Kind\":\"Surface.City.1\",", "Item" => "\"Id\":\"Item[0]\",", _ => "" };
        ObjectNode node = Read(className, json: $$"""{{{kind}}"{{document}}":"{{name}}"}""");
        Assert.Equal(number, ((IntegerNode)node.Find(member)!).Value);
        Assert.Contains($"\"{document}\":\"{name}\"", Write(className, node), comparisonType: StringComparison.Ordinal);
    }

    /// <summary>The original leaves the number 0 out. The document names its entry, and leaves out none.</summary>
    [Fact]
    public void TheFirstEntryIsWrittenAndNoneIsLeftOut()
    {
        ObjectNode empty = new(className: null, slot: null);
        Assert.Contains("\"Race\":\"Human\"", Write("Hero", node: empty), comparisonType: StringComparison.Ordinal);
        ObjectNode human = Read("Hero", json: """{"Kind":"Human.Hero","Race":"Human"}""");
        Assert.Null(human.Find("Race"));

        ObjectNode none = Read("Hero", json: """{"Kind":"Human.Hero"}""");
        Assert.Equal(-1, ((IntegerNode)none.Find("Race")!).Value);
        Assert.DoesNotContain("Race", Write("Hero", node: none), comparisonType: StringComparison.Ordinal);

        // An original file that stores the zero gets it back.
        ObjectNode stored = Read("Hero", json: """{"Kind":"Human.Hero","Race":"Human","$original":{"Race":0}}""");
        Assert.Equal(0, ((IntegerNode)stored.Find("Race")!).Value);
        string text = Write("Hero", node: stored);
        Assert.Contains("\"Race\":\"Human\"", text, comparisonType: StringComparison.Ordinal);
        Assert.Contains("$original", text, comparisonType: StringComparison.Ordinal);
        Assert.Equal(0, ((IntegerNode)Read("Hero", json: text).Find("Race")!).Value);
    }

    /// <summary>The game writes these members always, and a missing one ends in an error after the load.</summary>
    [Theory]
    [InlineData("Player", "Race")]
    [InlineData("Hero", "Kind")]
    [InlineData("Unit", "Kind")]
    [InlineData("UnitProduction", "Kind")]
    [InlineData("CommandCombatAction", "Ability")]
    [InlineData("CommandedAbilityData", "CommandAbility")]
    [InlineData("ConstructStructureTokenEvent", "Control")]
    [InlineData("CombatUnit", "CombatPlayer")]
    [InlineData("CombatUnit", "Troop", """{"CombatPlayer":"CombatPlayer[0]"}""")]
    [InlineData("UnitEnchantmentAbilityData", "Enchantment")]
    [InlineData("CombatEventLog", "Logbook")]
    [InlineData("DiplomaticActionEventLog", "Action")]
    public void AMemberThatTheGameNeedsIsNotLeftOut(string className, string member, string json = "{}")
    {
        FormatDiagnostic refusal = Refusal(className, json);
        Assert.Equal((Codes.MissingMember, $"root.{member}", $"Class {className} needs {member}."), (refusal.Code, refusal.Path, refusal.Message));
    }

    /// <summary>The independents have no race, and the document says so.</summary>
    [Fact]
    public void ThePlayerOfTheIndependentsHasTheRaceNone()
    {
        ObjectNode independents = Read("Player", json: """{"Race":"None","LeaderSetup":{"Kind":"Human.Leader"}}""");
        Assert.Equal(-1, ((IntegerNode)independents.Find("PlayerRace")!).Value);
        Assert.Contains("\"Race\":\"None\"", Write("Player", node: independents), comparisonType: StringComparison.Ordinal);
    }

    /// <summary>An entry of another library has no name, and the name of an entry of the system library means another one.</summary>
    [Theory]
    [InlineData("Hero", """{"Kind":"Human.Hero","LibraryHero":"Conan","LibraryName":"Mine"}""", "root.LibraryHero", "LibraryHero[1]")]
    [InlineData("Item", """{"Id":"Item[3]","LibraryName":"Mine","Kind":"HelmOfGlory"}""", "root.Kind", "ItemKind[1]")]
    public void ANameOfTheSystemLibraryIsRefusedWithAnotherLibrary(string className, string json, string path, string form)
    {
        FormatDiagnostic refusal = Refusal(className, json);
        Assert.Equal((Codes.UnknownName, path, $"The entries of the library \"Mine\" have no names. Give the number of the entry as \"{form}\"."), (refusal.Code, refusal.Path, refusal.Message));
    }

    [Theory]
    [InlineData("\"Flying\"", Codes.Type, "root.Abilities", "Abilities is a list of names, such as [\"Walking\"].")]
    [InlineData("[\"Ability[-1]\"]", Codes.Range, "root.Abilities[0]", "Abilities has no number below 0.")]
    public void AWrongSetOfNamesIsRefusedWithTheNameOfTheMember(string abilities, string code, string path, string message)
    {
        FormatDiagnostic refusal = Refusal("Unit", json: $$"""{"Kind":"Human.Archer","Abilities":{{abilities}}}""");
        Assert.Equal((code, path, message), (refusal.Code, refusal.Path, refusal.Message));
    }

    /// <summary>The original leaves out a zero, so a file that stores one keeps it in the residue.</summary>
    [Fact]
    public void AStoredZeroOfACaseIsResidue()
    {
        const string stored = """{"$case":"ProduceUnit","Unit":"Human.Archer","$original":{"Parameter":0}}""";
        ObjectNode order = Read("ProductionItem", json: stored);
        Assert.Equal(0, ((IntegerNode)order.Find("Parameter")!).Value);
        Assert.Equal(stored, Write("ProductionItem", node: order));
        Assert.Null(Read("ProductionItem", json: """{"$case":"ProduceUnit","Unit":"Human.Archer"}""").Find("Parameter"));
        Assert.Equal(1, ((IntegerNode)Read("ProductionItem", json: stored.Replace("Human.Archer", "Human.Priest")).Find("Parameter")!).Value);
    }

    [Fact]
    public void AFloodKeepsTheNamesOfTheTerrain()
    {
        const string flood = """{"Width":2,"Height":1,"OriginalTerrain":[{"X":0,"Y":0,"Terrain":"Grass","Overlay":"None"},{"X":1,"Y":0,"Terrain":"Dirt","Overlay":"Hill"}]}""";
        ObjectNode control = Read("FloodControl", json: flood);
        Assert.Equal([1, 0xFF, 12, 2], ((BytesNode)control.Find("OriginalTerrain")!).Data);
        Assert.Equal(flood, Write("FloodControl", node: control));
        Assert.Equal((Codes.UnknownName, "root.OriginalTerrain[1].Overlay"), (Refusal("FloodControl", json: flood.Replace("Hill", "Hil")).Code, Refusal("FloodControl", json: flood.Replace("Hill", "Hil")).Path));
    }

    /// <summary>The names of the system library are no names for the numbers of another library.</summary>
    [Fact]
    public void AnotherLibraryHasNumbers()
    {
        ObjectNode item = Read("Item", json: """{"Id":"Item[3]","LibraryName":"Mine","Kind":"ItemKind[98]"}""");
        Assert.Contains("\"Kind\":\"ItemKind[98]\"", Write("Item", node: item), comparisonType: StringComparison.Ordinal);
        ObjectNode system = Read("Item", json: """{"Id":"Item[3]","Kind":"ItemKind[98]"}""");
        Assert.Equal("""{"Id":"Item[3]","Kind":"BlackDagger"}""", Write("Item", node: system));
    }

    [Fact]
    public void AFlagIsTrueAndAnotherNumberStays()
    {
        Assert.Equal("""{"Kind":"Surface.Mine","Razed":true}""", Write("Mine", node: Read("Mine", json: """{"Kind":"Surface.Mine","Razed":true}""")));
        Assert.Equal("""{"Kind":"Surface.Mine","Razed":2}""", Write("Mine", node: Read("Mine", json: """{"Kind":"Surface.Mine","Razed":2}""")));
        Assert.Equal(Codes.Type, Refusal("Mine", json: """{"Kind":"Surface.Mine","Razed":"yes"}""").Code);
    }

    [Fact]
    public void ASetTakesItsNamesInAnyOrder()
    {
        ObjectNode unit = Read("Unit", json: """{"Kind":"Human.Archer","Abilities":["HolyImmunity","Forestry"]}""");
        Assert.Contains("""["Forestry","HolyImmunity"]""", Write("Unit", node: unit), comparisonType: StringComparison.Ordinal);
        FormatDiagnostic twice = Refusal("Unit", json: """{"Kind":"Human.Archer","Abilities":["Forestry","HolyImmunity","Forestry"]}""");
        Assert.Equal((Codes.Duplicate, "root.Abilities[2]"), (twice.Code, twice.Path));
        FormatDiagnostic nested = Refusal("Unit", json: """{"Kind":"Human.Archer","Abilities":[["Forestry"]]}""");
        Assert.Equal((Codes.Type, "root.Abilities[0]"), (nested.Code, nested.Path));
    }

    /// <summary>A message says where the name stands and which names are close.</summary>
    [Theory]
    [InlineData("Unit", """{"Kind":"Human.Swordman"}""", "root.Kind", "\"Human.Swordman\" is not a unit kind. Nearest: \"Human.Swordsman\"")]
    [InlineData("Hero", """{"Kind":"Human.Hero","Race":"elf"}""", "root.Race", "\"elf\" is not a race. The names are \"Human\"")]
    [InlineData("Hero", """{"Kind":"Human.Hero","CastingSpell":"Hatered"}""", "root.CastingSpell", "\"Hatered\" is not a spell. Nearest: \"Hatred\"")]
    [InlineData("Hero", """{"Kind":"Human.Hero","Abilities":["Forestri"]}""", "root.Abilities[0]", "Nearest: \"Forestry\"")]
    [InlineData("City", """{"Kind":"Surface.City.1","WallType":"Iron"}""", "root.WallType", "The names are \"None\", \"Wood\", \"Stone\", \"Random\".")]
    public void AWrongNameIsRefusedWithTheCloseOnes(string className, string json, string path, string text)
    {
        FormatDiagnostic refusal = Refusal(className, json);
        Assert.Equal((Codes.UnknownName, path), (refusal.Code, refusal.Path));
        Assert.Contains(text, refusal.Message, comparisonType: StringComparison.Ordinal);
    }

    /// <summary>The number 0 is a unit kind, so an order without its unit is no order for that kind.</summary>
    [Theory]
    [InlineData("ProduceUnit", Codes.MissingMember)]
    [InlineData("Migrate", Codes.MissingMember)]
    [InlineData("ResearchSpell", null)]
    public void AnOrderNamesWhatItMakes(string kind, string? code)
    {
        string order = $$"""{"$case":"{{kind}}"}""";
        if (code is null)
        {
            Assert.NotNull(Read("ProductionItem", json: order));
            return;
        }

        Assert.Equal((code, "root"), (Refusal("ProductionItem", json: order).Code, Refusal("ProductionItem", json: order).Path));
    }

    /// <summary>The map of a battle has a list of objects of its own, with the same numbers.</summary>
    [Theory]
    [InlineData("game", "Surface.Crypt")]
    [InlineData("tactical", "Combat.Dirt.GiantToadStools.4")]
    public void TheKindOfAMapObjectFollowsFromTheMap(string engine, string name)
    {
        ObjectNode node = DocumentBackend.Read((JsonObject)JsonReader.Parse($$"""{"Kind":"{{name}}"}"""), schemaClass: Class("Hex"), schema: FormatSchema.Current, engine);
        Assert.Equal(99, ((IntegerNode)node.Find("ResourceId")!).Value);
        Assert.Equal($$"""{"Kind":"{{name}}"}""", JsonWriter.ToMinimalText(DocumentBackend.Write(node, schemaClass: Class("Hex"), schema: FormatSchema.Current, engine)));
    }

    [Fact]
    public void APlainNumberOfACatalogIsRefused()
    {
        FormatDiagnostic refusal = Refusal("Hero", json: """{"Kind":"Human.Hero","Race":4}""");
        Assert.Equal((Codes.Type, "root.Race"), (refusal.Code, refusal.Path));
        Assert.Contains("the name of a race", refusal.Message, comparisonType: StringComparison.Ordinal);
    }

    [Fact]
    public void AWrongMemberIsRefusedWithTheCloseOnes()
    {
        FormatDiagnostic refusal = Refusal("Unit", json: """{"Abilitys":[]}""");
        Assert.Equal(Codes.UnknownMember, refusal.Code);
        Assert.Contains("\"Abilities\"", refusal.Message, comparisonType: StringComparison.Ordinal);
    }

    /// <summary>A catalog that the schema names is there, and so is each enum.</summary>
    [Fact]
    public void EachNamesFactHasItsNames()
    {
        SchemaProperty[] named = [.. FormatSchema.Current.Classes.SelectMany(static known => known.Own).Where(static property => property.Names is not null)];
        Assert.True(named.Length > 60);
        Assert.All(named, static property => Assert.NotNull(property.Names!.NameOf(1)));
    }
}
