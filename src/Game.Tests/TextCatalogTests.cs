using System.Reflection;
using Aow.Formats.Texts;
using Aow.Game.Magic.Abilities;
using Aow.Game.Text;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Platform;
using Aow.Rtl.Localize;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

public sealed class TextCatalogTests(ITestOutputHelper output)
{
    [Fact]
    public void ExactThenDomainThenDictionaryThenNeighborThenElsewhereThenEnglishThenSource()
    {
        TextPlace place = new("AoW", Form: "TMenu", Component: "Close");
        TextCatalog english = new([
            new("Close", Translation: "English exact", References: ["AoW/TMenu/Close"], Flags: []),
            new("Close", Translation: "English domain", References: ["AoW/TMenu/Other"], Flags: []),
        ]);
        TextCatalog catalog = new([
            new("Close", Translation: "Exact", References: ["Release", "AoW/TMenu/Close"], Flags: [], Label: "one"),
            new("Close", Translation: "Domain", References: ["AoW"], Flags: [], Label: "two"),
            new("Close", Translation: "Neighbor", References: ["AoW/TMenu/Other"], Flags: [], Label: "three"),
            new("Close", Translation: "Draft", References: ["AoW/TMenu/Close"], Flags: ["fuzzy"]),
            new("Close", Translation: "", References: ["AoW/TMenu/Close"], Flags: []),
        ], next: english);
        MldDictionary dictionary = FormListLanguage780Tests.SampleDictionary(("Close", "Dictionary"));
        Assert.Equal("Exact", catalog.Translate("Close", place: place, dictionary: dictionary));
        TextPlace another = place with { Component = "Back" };
        Assert.Equal("Domain", catalog.Translate("Close", place: another, dictionary: dictionary));
        // An entry for one control serves another one only when the dictionary has nothing.
        TextCatalog neighbor = new([
            new("Close", Translation: "Neighbor", References: ["AoW/TMenu/Other"], Flags: []),
            new("Close", Translation: "Other domain", References: ["Release"], Flags: []),
        ], next: english);
        Assert.Equal("Dictionary", neighbor.Translate("Close", place: another, dictionary: dictionary));
        Assert.Equal("Neighbor", neighbor.Translate("Close", place: another));
        Assert.Equal("Neighbor", neighbor.Translate("Close", place: place with { Component = "Other" }, dictionary: dictionary));
        TextCatalog fallback = new([
            new("Close", Translation: "Other domain", References: ["Release"], Flags: []),
            new("Close", Translation: "", References: [], Flags: []),
            new("Close", Translation: "Draft", References: [], Flags: ["fuzzy"]),
        ], next: english);
        Assert.Equal("Dictionary", fallback.Translate("Close", place: place, dictionary: dictionary));
        MldDictionary same = FormListLanguage780Tests.SampleDictionary(("Close", "Close"));
        Assert.Equal("Close", fallback.Translate("Close", place: place, dictionary: same));
        dictionary.SetLanguage(0);
        Assert.Equal("Other domain", fallback.Translate("Close", place: place, dictionary: dictionary));
        TextCatalog empty = new([], next: english, tag: "jbo");
        Assert.Equal("English exact", empty.Translate("Close", place: place));
        Assert.Equal("English domain", empty.Translate("Close", place: another));
        Assert.Equal("Open", empty.Translate("Open", place: place));
        Assert.Equal("Other domain", fallback.Translate("Close", place: new("CustMaps")));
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
    public void EnglishUndeadComesFromTheResourceDomainForEveryDomainAndWithoutAnOpenDictionary()
    {
        using IvBinaryDictionary dictionary = new() { FileName = Path.Combine("Dict", "ResStr.mld") };
        foreach (int column in new[] { 0, 1, 2 })
        {
            dictionary.SetLanguage(column);
            Assert.Equal("Undead", dictionary.Translate("Undead(plural)"));
        }

        dictionary.FileName = Path.Combine("Dict", "Release.mld");
        Assert.Equal("Undead", dictionary.Translate("Undead(plural)"));
    }

    internal static Dictionary<string, string> PortConstants()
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

        return constants;
    }

    /// <summary>The texts of the port with a number in them.</summary>
    internal static Dictionary<string, PluralText> PortPlurals()
        => IdentityHashCarrierTests.ProductAssemblies().SelectMany(assembly => assembly.GetTypes()).Where(type => type.IsDefined(typeof(PortTextsAttribute)))
            .SelectMany(type => type.GetProperties(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)).Where(property => property.PropertyType == typeof(PluralText))
            .ToDictionary(property => $"OpenAoW/{property.DeclaringType!.Name}.{property.Name}", elementSelector: property => (PluralText)property.GetValue(null)!);

    [Fact]
    public void EachPortTextHasFourTranslationsAndItsReferencesStillExist()
    {
        Dictionary<string, string> constants = PortConstants();
        Assert.NotEmpty(constants);
        Dictionary<string, PluralText> plurals = PortPlurals();
        Assert.NotEmpty(plurals);
        foreach (string tag in new[] { "en", "de", "fr", "it", "es" })
        {
            PoFile file = EmbeddedTexts.Read(tag);
            Assert.Equal(tag, file.Language);
            foreach (TextEntry entry in file.Entries)
            {
                foreach (string reference in entry.References.Where(reference => reference.StartsWith("OpenAoW/", comparisonType: StringComparison.Ordinal)))
                {
                    Assert.Equal(entry.Plural is null ? (constants[reference], null) : (plurals[reference].Singular, (string?)plurals[reference].Plural), (entry.Text, entry.Plural));
                }
            }

            if (tag != "en")
            {
                foreach (string reference in plurals.Keys)
                {
                    TextEntry entry = Assert.Single(file.Entries, entry => entry.References.Contains(reference));
                    Assert.Equal(file.PluralRule!.FormsCount, entry.PluralTranslations.Length);
                    Assert.DoesNotContain("", collection: entry.PluralTranslations);
                }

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
    public void PortLabelsFollowTheSavedLanguageAndFitTheirControls()
    {
        foreach ((GameSettings.Language language, string description, string spheres, string decrease, string increase, string previousItems, string nextItems) in new[]
        {
            (GameSettings.Language.English, "Description", "Spheres", "Decrease", "Increase",
                "Shows the previous items on the ground.", "Shows the next items on the ground."),
            (GameSettings.Language.German, "Beschreibung", "Sphären", "Verringern", "Erhöhen",
                "Zeigt die vorherigen Gegenstände auf dem Boden.", "Zeigt die nächsten Gegenstände auf dem Boden."),
            (GameSettings.Language.French, "Description", "Sphères", "Diminuer", "Augmenter",
                "Affiche les articles précédents sur le sol.", "Affiche les articles suivants sur le sol."),
            (GameSettings.Language.Italian, "Descrizione", "Sfere", "Riduci", "Aumenta",
                "Mostra gli oggetti precedenti a terra.", "Mostra gli oggetti successivi a terra."),
            (GameSettings.Language.Spanish, "Descripción", "Esferas", "Disminuir", "Aumentar",
                "Muestra los elementos anteriores en el suelo.", "Muestra los elementos siguientes en el suelo."),
        })
        {
            WindowLayoutCheck.Boot(width: 640, height: 480, language: language, body: (form, host) =>
            {
                Assert.Equal(description, PortMessage.Translate(PortText.Description));
                Assert.Equal(spheres, PortMessage.Translate(PortText.Spheres));
                Assert.Equal(decrease, PortMessage.Translate(PortText.Decrease));
                Assert.Equal(increase, PortMessage.Translate(PortText.Increase));
                CheckMenus(form, language: language);
                WindowLayoutCheck.Resize(form, 640, 480);
                LeaderSetupWindow dialog = SmallSetupWindowTests.OpenLeader(form);
                SmallWindowTests.Tap(form, control: dialog.NextButton);
                SmallWindowTests.Tap(form, control: dialog.ClearButton);
                host.CursorShown = false;
                CheckButtons(form, pane: dialog.Phase2Panel, language: language, picture: "leader",
                    removeName: "RemoveAbility", addName: "AddAbility", decrease: decrease, increase: increase);
            });

            WindowLayoutCheck.Boot(640, 480, language: language, loadSave: true, body: (form, host) =>
            {
                (Troop unit, Hero hero, _) = SmallUnitWindowTests.Subjects(SmallWindowTests.Map(form));
                foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
                {
                    WindowLayoutCheck.Resize(form, width, height);
                    CheckTab(form, troop: unit, language: language, expected: description, picture: "description");
                    CheckTab(form, troop: hero, language: language, expected: spheres, picture: "spheres");
                    Assert.Equal([previousItems], form.UI.UnitWindow.GroundPreviousButton.ToolTipText);
                    Assert.Equal([nextItems], form.UI.UnitWindow.GroundNextButton.ToolTipText);
                }

                WindowLayoutCheck.Resize(form, 640, 480);
                HeroUpgradeDialog dialog = SmallSetupWindowTests.OpenLevelUp(form, extraLevelsCount: 3);
                host.CursorShown = false;
                CheckButtons(form, pane: dialog.Window, language: language, picture: "level-up",
                    removeName: "RemoveBtn", addName: "AddAbilityBtn", decrease: decrease, increase: increase);
            });
        }
    }

    private void CheckMenus(MainForm form, GameSettings.Language language)
    {
        Component popups = form.UI.PopupWindows;
        Menu[] menus = [.. Enumerable.Range(0, count: popups.ComponentCount).Select(index => popups.Components[index]).OfType<Menu>()];
        foreach ((int width, int height) in (ReadOnlySpan<(int, int)>)[(640, 480), .. WindowLayoutCheck.SmallImages])
        {
            WindowLayoutCheck.Resize(form, width, height);
            foreach (string name in new[] { "EndMenu", "HelpMenu", "TCHelpMenu" })
            {
                Menu menu = menus.Single(menu => menu.Name == name);
                menu.IsHidden = false;
                menu.SetVisible(true);
                menu.SetWinLeft(20);
                menu.SetWinTop(20);
                WindowLayoutCheck.Draw(form, pictureName: $"{name}-{language}");
                Assert.Equal(3, menu.Items.Count);
                string source = name == "EndMenu" ? PortText.ExitToDesktop : PortText.Website;
                string? expected = FormListLanguage780Tests.PortLine(source, form: "TPopupWindows",
                    component: name, column: LocalizationLanguage.Column((int)language));
                Assert.Equal(expected, menu.Items[2]);
                CheckWidth(form, language: language, control: menu, text: menu.Items[2], room: FormListPicture780Tests.MenuTextRoom(menu));
                menu.Visible = false;
            }
        }
    }

    private void CheckTab(MainForm form, Troop troop, GameSettings.Language language, string expected, string picture)
    {
        UnitWindow dialog = form.UI.UnitWindow;
        form.UI.General.SelectedUnit = troop;
        dialog.ShowUnit();
        dialog.SelectTab(UnitWindow.UnitTab.Details);
        WindowLayoutCheck.Draw(form, pictureName: $"{picture}-{language}");
        TabPanel tabs = dialog.UnitTabs;
        Assert.Equal(expected, tabs.Items[tabs.Selected]);
        CheckWidth(form, language: language, control: tabs, text: expected, room: tabs.WinWidth / tabs.Items.Count);
        dialog.MainWindow.Visible = false;
    }

    private void CheckButtons(MainForm form, BaseWindow pane, GameSettings.Language language, string picture,
        string removeName, string addName, string decrease, string increase)
    {
        Button removeButton = (Button)SmallSetupWindowTests.Find(pane, name: removeName);
        Button addButton = (Button)SmallSetupWindowTests.Find(pane, name: addName);
        foreach ((int width, int height) in (ReadOnlySpan<(int, int)>)[(640, 480), .. WindowLayoutCheck.SmallImages])
        {
            WindowLayoutCheck.Resize(form, width, height);
            TitleSceneSizeTests.Step(form);
            SmallWindowTests.Tap(form, control: SmallSetupWindowTests.Find(pane, name: "AttPnl"));
            WindowLayoutCheck.Draw(form, pictureName: $"{picture}-{language}");
            Assert.Equal((decrease, increase), (removeButton.Text, addButton.Text));
            CheckWidth(form, language: language, control: removeButton, text: decrease, room: removeButton.WinWidth);
            CheckWidth(form, language: language, control: addButton, text: increase, room: addButton.WinWidth);
        }
    }

    private void CheckWidth(MainForm form, GameSettings.Language language, UIComponent control, string text, int room)
    {
        Assert.True(control.Visible);
        int width = control.Font.GetTextWidth(text);
        WindowManager manager = form.UI.General.Manager;
        string measurement = $"{language} {manager.WinWidth}x{manager.WinHeight} {control.Name} {text} width {width} room {room}";
        output.WriteLine(measurement);
        Assert.True(width <= room, userMessage: measurement);
    }
}
