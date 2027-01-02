using System.Buffers.Binary;
using System.Collections.ObjectModel;
using System.Text;
using Aow.Formats.Texts;
using Aow.ModTool.Texts;
using Aow.Rtl.Localize;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 536. The production queue of a city copied the tooltip of the ability list. The queue says what it shows.
/// The ability list keeps the text of the original.
/// </summary>
public sealed class ProductionQueueTextTests
{
    private const string Source = "Lists unit's abilities";
    private const string Queue = "Shows the production queue.";
    private const string GermanList = "Liste der Einheitenfähigkeiten";

    [Theory]
    [InlineData("en", "Shows the production queue.")]
    [InlineData("de", "Zeigt die Produktionswarteschlange.")]
    [InlineData("fr", "Affiche la file de production.")]
    [InlineData("it", "Mostra la coda di produzione.")]
    [InlineData("es", "Muestra la cola de producción.")]
    public void TheProductionQueueNamesTheQueue(string tag, string text)
    {
        TextCatalog catalog = LocalizationRuntime.Catalog(tag);
        Assert.Equal(text, catalog.Translate(Source, place: new("AoW", Form: "TCityScreen", Component: "QueueLB")));
        Assert.Equal(text, catalog.Translate(Source, place: new("AoW", Form: "TProductionScreen", Component: "QueueLB")));
    }

    [Fact]
    public void TheAbilityListKeepsTheDictionaryWhenTheEnglishCellIsEmpty()
    {
        TextCatalog english = LocalizationRuntime.Catalog("en");
        TextCatalog german = LocalizationRuntime.Catalog("de");
        MldDictionary dictionary = Dictionary();
        Assert.Equal(Source, english.Translate(Source, place: new("AoW", Form: "TCityScreen", Component: "UAbilitiesLB"), dictionary: dictionary));
        Assert.Equal(Source, english.Translate(Source, place: new("AoW", Form: "TLeaderSetupWin", Component: "SelectedAbilities"), dictionary: dictionary));
        Assert.Equal(Queue, english.Translate(Source, place: new("AoW", Form: "TCityScreen", Component: "QueueLB"), dictionary: dictionary));
        dictionary.SetLanguage(2);
        Assert.Equal(GermanList, german.Translate(Source, place: new("AoW", Form: "TProductionScreen", Component: "UAbilitiesLB"), dictionary: dictionary));
        Assert.Equal("Zeigt die Produktionswarteschlange.", german.Translate(Source, place: new("AoW", Form: "TProductionScreen", Component: "QueueLB"), dictionary: dictionary));
    }

    [Fact]
    public void TheExportKeepsOneRowForEachPlaceOfTheQueueRepair()
    {
        ReadOnlyCollection<string> translations = new List<string>
        {
            "",
            GermanList,
            "Répertorie les facultés des unités.",
            "Répertorie les facultés des unités.",
            "Répertorie les facultés des unités.",
        }.AsReadOnly();
        MldEntry cityQueue = new(0, Offset: 0, Native: Source, Form: "TCityScreen", Component: "QueueLB", Translations: translations);
        MldEntry productionQueue = new(1, Offset: 0, Native: Source, Form: "TProductionScreen", Component: "QueueLB", Translations: translations);
        MldEntry abilities = new(2, Offset: 0, Native: Source, Form: "TCityScreen", Component: "UAbilitiesLB", Translations: translations);
        ILookup<string, string> names = Array.Empty<string>().ToLookup(value => value);
        IReadOnlyList<PlacedText> texts = GameTexts.Collect(
            new Dictionary<string, IReadOnlyList<MldEntry>> { [GameTexts.Screens] = [cityQueue, productionQueue, abilities] },
            asked: [],
            codeNames: names,
            codeTexts: new HashSet<string>());
        PlacedText[] rows = [.. texts.Where(text => text.Text == Source)];
        // Each dictionary row keeps its own place. The two queue rows carry the repair. The ability list keeps the original.
        Assert.Equal(3, rows.Length);
        Assert.Equal(3, rows.SelectMany(row => row.References).Distinct().Count());
        PlacedText city = Assert.Single(rows, row => row.References.Contains("AoW/TCityScreen/QueueLB"));
        PlacedText production = Assert.Single(rows, row => row.References.Contains("AoW/TProductionScreen/QueueLB"));
        Assert.Equal("AoW/TCityScreen/QueueLB", Assert.Single(city.References));
        Assert.Equal("AoW/TProductionScreen/QueueLB", Assert.Single(production.References));
        Assert.Equal("Zeigt die Produktionswarteschlange.", city.Official[0]);
        Assert.Equal("Zeigt die Produktionswarteschlange.", production.Official[0]);
        PlacedText list = Assert.Single(rows, row => row.References.Contains("AoW/TCityScreen/UAbilitiesLB"));
        Assert.Equal("AoW/TCityScreen/UAbilitiesLB", Assert.Single(list.References));
        Assert.Equal(GermanList, list.Official[0]);

        // The export joins the two places that share the repair. The ability list stays on its own entry.
        LanguageFolder folder = LanguageExport.From(texts, tag: "de");
        PoEntry repair = Assert.Single(folder.Files.SelectMany(file => file.Document.Entries), entry => entry.Text.References.Contains("AoW/TCityScreen/QueueLB"));
        Assert.Contains("AoW/TProductionScreen/QueueLB", collection: repair.Text.References);
        Assert.DoesNotContain("AoW/TCityScreen/UAbilitiesLB", collection: repair.Text.References);
        PoEntry ability = Assert.Single(folder.Files.SelectMany(file => file.Document.Entries), entry => entry.Text.References.Contains("AoW/TCityScreen/UAbilitiesLB"));
        Assert.DoesNotContain("AoW/TProductionScreen/QueueLB", collection: ability.Text.References);
    }

    [Fact]
    public void APluralRowKeepsTheEntryOfThePort()
    {
        PlacedText plural = new("One unit", References: ["ResStr"], Official: ["ein", "un", "uno", "uno"], Plural: "Many units", OfficialPlural: ["viele", "plusieurs", "molti", "muchos"]);
        List<PlacedText> texts = [plural];
        List<PlacedText> portTexts = [new("One unit", References: ["ResStr"], Official: ["EINS", "UN", "UNO", "UNO"])];
        GameTexts.FoldPlaceRepairs(texts, portTexts);
        PlacedText kept = Assert.Single(portTexts);
        Assert.Equal("EINS", actual: kept.Official[0]);
        Assert.Equal("ein", actual: texts[0].Official[0]);
    }

    [Fact]
    public void ASingleRowTakesTheEntryOfThePort()
    {
        List<PlacedText> texts = [new("One unit", References: ["ResStr"], Official: ["ein", "un", "uno", "uno"])];
        List<PlacedText> portTexts = [new("One unit", References: ["ResStr"], Official: ["EINS", "UN", "UNO", "UNO"])];
        GameTexts.FoldPlaceRepairs(texts, portTexts);
        Assert.Empty(portTexts);
        Assert.Equal("EINS", actual: texts[0].Official[0]);
    }

    // English is an empty cell. German is the sentence of the ability list.
    private static MldDictionary Dictionary()
    {
        using MemoryStream stream = new();
        using (BinaryWriter writer = new(stream, encoding: Encoding.ASCII, leaveOpen: true))
        {
            byte[] header = new byte[42];
            "MLD\x03"u8.CopyTo(header);
            header[4] = header[5] = header[6] = 1;
            BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(12), value: 3);
            BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(14), value: 42);
            BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(18), value: 1);
            BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(20), value: 120);
            writer.Write(header);
            for (ushort language = 0; language < 3; language++)
            {
                writer.Write((ushort)26);
                writer.Write(language);
                writer.Write("en"u8);
                writer.Write((ushort)1);
                writer.Write("US"u8);
                writer.Write((ushort)0);
                writer.Write((ushort)0);
                writer.Write((ushort)0);
                writer.Write((ushort)1_252);
                writer.Write((byte)0);
                writer.Write((ushort)0);
                writer.Write((ushort)0);
                writer.Write((ushort)0);
                writer.Write((byte)0);
            }

            Text(Source);
            Text("TCityScreen");
            Text("UAbilitiesLB");
            Text("");
            Text(GermanList);

            // The header names code page 1252. The reader decodes those bytes with Cp1252. ASCII replaces ä with a question mark.
            void Text(string value)
            {
                byte[] bytes = Cp1252.Encode(value);
                writer.Write((ushort)bytes.Length);
                writer.Write(bytes);
            }
        }

        stream.Position = 0;
        MldDictionary dictionary = new();
        dictionary.Read(stream);
        return dictionary;
    }
}
