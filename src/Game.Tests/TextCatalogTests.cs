using System.Reflection;
using Aow.Formats.Texts;
using Aow.Game.Text;
using Aow.Game.UI.Windows;
using Aow.Rtl.Localize;

namespace Aow.Game.Tests;

public sealed class TextCatalogTests
{
    [Fact]
    public void ExactThenDomainThenDictionaryThenEnglishThenSource()
    {
        TextPlace place = new("AoW", Form: "TMenu", Component: "Close");
        TextCatalog english = new([
            new("Close", Translation: "English exact", References: ["AoW/TMenu/Close"], Flags: []),
            new("Close", Translation: "English domain", References: ["AoW/TMenu/Other"], Flags: []),
        ]);
        TextCatalog catalog = new([
            new("Close", Translation: "Exact", References: ["Release", "AoW/TMenu/Close"], Flags: [], Label: "one"),
            new("Close", Translation: "Domain", References: ["AoW/TMenu/Other"], Flags: [], Label: "two"),
            new("Close", Translation: "Draft", References: ["AoW/TMenu/Close"], Flags: ["fuzzy"]),
            new("Close", Translation: "", References: ["AoW/TMenu/Close"], Flags: []),
        ], english: english);
        MldDictionary dictionary = FormListLanguage780Tests.SampleDictionary(("Close", "Dictionary"));
        Assert.Equal("Exact", catalog.Translate("Close", place: place, dictionary: dictionary));
        TextPlace another = place with { Component = "Back" };
        Assert.Equal("Domain", catalog.Translate("Close", place: another, dictionary: dictionary));
        TextCatalog fallback = new([
            new("Close", Translation: "Other domain", References: ["Release"], Flags: []),
            new("Close", Translation: "", References: [], Flags: []),
            new("Close", Translation: "Draft", References: [], Flags: ["fuzzy"]),
        ], english: english);
        Assert.Equal("Dictionary", fallback.Translate("Close", place: place, dictionary: dictionary));
        MldDictionary same = FormListLanguage780Tests.SampleDictionary(("Close", "Close"));
        Assert.Equal("Close", fallback.Translate("Close", place: place, dictionary: same));
        dictionary.SetLanguage(0);
        Assert.Equal("English exact", fallback.Translate("Close", place: place, dictionary: dictionary));
        Assert.Equal("English domain", fallback.Translate("Close", place: another));
        Assert.Equal("Close", fallback.Translate("Close", place: new("CustMaps")));
    }

    [Fact]
    public void EntriesWithoutReferencesServeEveryDomainAndOnlyPoUsesLineFeeds()
    {
        TextCatalog catalog = new([
            new("a\nb", Translation: "first\nsecond", References: [], Flags: []),
            new("Day", Translation: "", References: [], Flags: [], Plural: "Days", PluralTranslations: ["one", "many"]),
        ]);
        MldDictionary dictionary = FormListLanguage780Tests.SampleDictionary(("x<eol>y", "result"));
        Assert.Equal("first\nsecond", catalog.Translate("a<eol>b", place: new("Release")));
        Assert.Equal("result", catalog.Translate("x<eol>y", place: new("Release"), dictionary: dictionary));
        Assert.Equal("x<eol>y", catalog.Translate("x<eol>y", place: new("Release")));
        Assert.Equal("Day", catalog.Translate("Day", place: new("ResStr")));
    }

    [Fact]
    public void EnglishUndeadComesFromTheResourceDomainEvenWithoutAnOpenDictionary()
    {
        using IvBinaryDictionary dictionary = new() { FileName = Path.Combine("Dict", "ResStr.mld") };
        foreach (int column in new[] { 0, 1, 2 })
        {
            dictionary.SetLanguage(column);
            Assert.Equal("Undead", dictionary.Translate("Undead(plural)"));
        }

        dictionary.FileName = Path.Combine("Dict", "Release.mld");
        Assert.Equal("Undead(plural)", dictionary.Translate("Undead(plural)"));
    }

    [Fact]
    public void EachPortTextHasFourTranslationsAndItsReferencesStillExist()
    {
        Dictionary<string, string> constants = [];
        foreach (Assembly assembly in IdentityHashCarrierTests.ProductAssemblies())
        {
            foreach (Type type in assembly.GetTypes().Where(type => type.IsDefined(typeof(PortTextsAttribute))))
            {
                foreach (FieldInfo field in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    if (field.IsLiteral && field.FieldType == typeof(string))
                    {
                        constants.Add($"OpenAoW/{type.Name}.{field.Name}", value: (string)field.GetRawConstantValue()!);
                    }
                }
            }
        }

        Assert.NotEmpty(constants);
        foreach (string tag in new[] { "en", "de", "fr", "it", "es" })
        {
            PoFile file = EmbeddedTexts.Read(tag);
            Assert.Equal(tag, file.Language);
            foreach (TextEntry entry in file.Entries)
            {
                foreach (string reference in entry.References.Where(reference => reference.StartsWith("OpenAoW/", comparisonType: StringComparison.Ordinal)))
                {
                    Assert.Equal(constants[reference], entry.Text);
                }
            }

            if (tag != "en")
            {
                foreach ((string reference, string text) in constants)
                {
                    TextEntry entry = Assert.Single(file.Entries, entry => entry.Text == text);
                    Assert.NotEmpty(entry.Translation);
                    Assert.DoesNotContain("fuzzy", collection: entry.Flags);
                    Assert.Contains(entry.References, place => place == reference || place.StartsWith("AoW/", comparisonType: StringComparison.Ordinal));
                }
            }
        }
    }

    [InstalledFact]
    public void EndMenuAndPortLabelsFollowTheSavedLanguage()
    {
        foreach ((GameSettings.Language language, string description, string spheres, string decrease, string increase) in new[]
        {
            (GameSettings.Language.English, "Description", "Spheres", "Decrease", "Increase"),
            (GameSettings.Language.German, "Beschreibung", "Sphären", "Verringern", "Erhöhen"),
            (GameSettings.Language.French, "Description", "Sphères", "Diminuer", "Augmenter"),
            (GameSettings.Language.Italian, "Descrizione", "Sfere", "Riduci", "Aumenta"),
            (GameSettings.Language.Spanish, "Descripción", "Esferas", "Disminuir", "Aumentar"),
        })
        {
            WindowLayoutCheck.Boot(width: 640, height: 480, language: language, body: (form, _) =>
            {
                Assert.Equal(description, LocalizationRuntime.TranslatePortText(PortText.Description));
                Assert.Equal(spheres, LocalizationRuntime.TranslatePortText(PortText.Spheres));
                Assert.Equal(decrease, LocalizationRuntime.TranslatePortText(PortText.Decrease));
                Assert.Equal(increase, LocalizationRuntime.TranslatePortText(PortText.Increase));
                Component popups = form.UI.PopupWindows;
                Menu menu = Enumerable.Range(0, count: popups.ComponentCount).Select(index => popups.Components[index])
                    .OfType<Menu>().Single(menu => menu.Name == "EndMenu");
                Assert.Equal(3, menu.Items.Count);
                string? expected = FormListLanguage780Tests.PortMenuLine("Exit to Desktop", form: "TPopupWindows",
                    component: "EndMenu", column: LocalizationLanguage.Column((int)language));
                Assert.Equal(expected, menu.Items[2]);
                menu.IsHidden = false;
                menu.SetVisible(true);
                menu.SetWinLeft(20);
                menu.SetWinTop(20);
                WindowLayoutCheck.Draw(form, pictureName: $"end-{language}");
            });
        }
    }
}
