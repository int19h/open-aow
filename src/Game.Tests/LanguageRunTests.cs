using System.Reflection;
using System.Text;
using Aow.Engine.Nodes;
using Aow.Engine.Storage;
using Aow.Formats;
using Aow.Game.Events;
using Aow.Game.Saves;
using Aow.Game.Session;
using Aow.Game.Text;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.ModTool.Texts;
using Aow.Platform;
using Aow.Rtl.Localize;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>
/// The game in a new language (docs/specs/texts.md). The test makes the language from the dictionaries of the installed
/// game: each translation is the English text between two marks, in files of the player's folder.
/// </summary>
public sealed class LanguageRunTests(ITestOutputHelper output)
{
    private const string MarkedTag = "x-marks";
    private const char StartMark = '[';
    private const char EndMark = ']';

    private static readonly string[] s_domains = ["AoW", "ResStr", "Release", "Campaign", "CampMaps", "CustMaps"];

    [InstalledFact]
    public void EveryFormTextEveryMessageAndTheFirstDayOfAMapFollowTheLanguage() => CheckWholeGame(WriteMarkedLanguage);

    /// <summary>The form that a translator passes on has codes in place of the English texts, and no screen shows a difference.</summary>
    [InstalledFact]
    public void EveryFormTextEveryMessageAndTheFirstDayOfAMapFollowAPublishedLanguage()
        => CheckWholeGame(static (userDirectory, settings) =>
        {
            WriteMarkedLanguage(userDirectory, settings);
            string folder = Path.Combine(userDirectory, "Text", MarkedTag);
            LanguageFolder published = PublicForm.From(LanguageFolder.Read(folder), warnings: []);
            foreach (LanguageFile file in published.Files)
            {
                File.WriteAllBytes(Path.Combine(folder, file.Name), bytes: file.Document.ToBytes());
                Assert.All(file.Document.Entries, action: entry => Assert.True(TextCode.IsCode(entry.Text.Text)));
            }
        });

    private void CheckWholeGame(Action<string, ISettingsStore> prepare)
        => WindowLayoutCheck.Boot(640, 480, prepare: prepare, body: (form, _) =>
        {
            TitleSceneSizeTests.Step(form);
            WindowLayoutCheck.Draw(form, pictureName: "language-title");
            CheckForms(form.UI);

            foreach (string message in Texts("ResStr"))
            {
                Assert.Equal(Marked(message).Replace("<eol>", newValue: "\n"), form.UI.Engine.TranslateResourceString(message));
            }

            CheckTree(form.UI.Engine.GamePack, domain: "Release", minimumCount: 900);

            StartFirstScenario(form);
            WindowLayoutCheck.Draw(form, pictureName: "language-map");
            Assert.Equal(1, form.UI.Engine.StrategicMap.Day);
            CheckTree(form.UI.Engine.StrategicMap, domain: "CustMaps", minimumCount: 5);
            Assert.Empty(LocalizationRuntime.TakeFaults());
        });

    /// <summary>The setup of the players reads a map before the game loads it, and the names of the leaders follow the language there too.</summary>
    [InstalledFact]
    public void LeaderNamesInTheSetupOfThePlayersFollowTheLanguage()
        => WindowLayoutCheck.Boot(640, 480, prepare: WriteMarkedLanguage, body: (form, _) =>
        {
            GameEngine engine = form.UI.Engine;
            HashSet<string> texts = [.. s_domains.SelectMany(Texts)];
            int translatedCount = 0;
            foreach (RtlFileEntry entry in RtlHost.Files.FindEntries(@"Scenario\Custom\*.hsm", attributes: 0))
            {
                string fileName = $@"Scenario\Custom\{entry.Name}";
                string[] names;
                using (StrategicMap preview = Preview(engine, fileName: fileName))
                {
                    Assert.Equal(0, preview.Day);
                    names = [.. preview.Players.Skip(1).Where(static player => player.Status != PlayerStatus.Terminated).Select(static player => player.LeaderSetup.HeroName)];
                }

                using SetupControl control = new(new SetupEvents(form.UI));
                Assert.True(control.PickMap(fileName, stored: static record => Assert.Fail(record.ToJson())), userMessage: fileName);
                string[] shown = [.. Enumerable.Range(0, count: control.Settings.Count).Select(i => control.Settings[i].Leader.HeroName)];
                Assert.Equal(names.Select(name => texts.Contains(name) ? Marked(name) : name), shown);
                translatedCount += names.Count(texts.Contains);
            }

            output.WriteLine($"{translatedCount} names of leaders");
            Assert.NotEqual(0, translatedCount);
        });

    /// <summary>
    /// The German names come from the dictionary of the shipped game and not from a folder. Four leaders of the maps in
    /// <c>Scenario/Custom</c> have a German name of their own.
    /// </summary>
    [InstalledFact]
    public void LeaderNamesInTheSetupOfThePlayersComeFromTheShippedGermanDictionary()
        => WindowLayoutCheck.Boot(640, 480, language: GameSettings.Language.German, body: (form, _) =>
        {
            Assert.False(LocalizationRuntime.HasLanguageFolder);
            GameEngine engine = form.UI.Engine;
            SortedSet<string> translatedNames = [with(StringComparer.Ordinal)];
            foreach (RtlFileEntry entry in RtlHost.Files.FindEntries(@"Scenario\Custom\*.hsm", attributes: 0))
            {
                string fileName = $@"Scenario\Custom\{entry.Name}";
                string[] names;
                using (StrategicMap preview = Preview(engine, fileName: fileName))
                {
                    names = [.. preview.Players.Skip(1).Where(static player => player.Status != PlayerStatus.Terminated).Select(static player => player.LeaderSetup.HeroName)];
                }

                using SetupControl control = new(new SetupEvents(form.UI));
                Assert.True(control.PickMap(fileName, stored: static record => Assert.Fail(record.ToJson())), userMessage: fileName);
                string[] shown = [.. Enumerable.Range(0, count: control.Settings.Count).Select(i => control.Settings[i].Leader.HeroName)];
                Assert.Equal(names.Select(static name => Shipped("CustMaps", language: "German", text: name)), shown);
                translatedNames.UnionWith(names.Where(static name => Shipped("CustMaps", language: "German", text: name) != name));
            }

            Assert.Equal(["Bottom", "Brag", "King Grimstone", "Snout"], actual: translatedNames);
        });

    /// <summary>
    /// The start of a campaign shows the leader of its first map before the load of that map. The shipped dictionaries keep the
    /// English names of both leaders, so a dictionary of the test in the folder of the player translates them.
    /// </summary>
    [InstalledFact]
    public void LeaderNameAtTheStartOfACampaignComesFromTheDictionary()
    {
        CheckCampaignLeader(side: 0, englishName: "Elric", germanName: "Elrich");
        CheckCampaignLeader(side: 1, englishName: "Talic", germanName: "Talich");
    }

    private static void CheckCampaignLeader(int side, string englishName, string germanName)
    {
        Assert.Equal(englishName, Shipped("CampMaps", language: "German", text: englishName));
        WindowLayoutCheck.Boot(640, 480, language: GameSettings.Language.German, prepare: (userDirectory, settings) =>
        {
            string folder = Path.Combine(userDirectory, "Dict");
            _ = Directory.CreateDirectory(folder);
            using BinaryWriter writer = new(File.Create(Path.Combine(folder, "CampMaps.mld")));
            RelationBandTests.WriteDictionary(writer, source: englishName, translated: englishName, secondTranslated: germanName);
        }, body: (form, _) =>
        {
            Assert.False(LocalizationRuntime.HasLanguageFolder);
            Assert.Equal(germanName, SmallCampaignPagesTests.OpenIntro(form, side: side).Leader.HeroName);
        });
    }

    /// <summary>A translator can write a wrong placeholder. The player sees the unfinished sentence, and the turn goes on.</summary>
    [InstalledFact]
    public void WrongPlaceholderOfATranslationDoesNotStopTheGame()
        => WindowLayoutCheck.Boot(640, 480, prepare: static (userDirectory, settings) =>
        {
            CopyTestLanguage(userDirectory);
            File.WriteAllText(Path.Combine(userDirectory, "Text", "zz", "9-wrong.po"), contents: "#: ResStr\nmsgid \"%s rebelled\"\nmsgstr \"%d zo % zu\"\n");
            settings.Write(LocalizationRuntime.LanguageTagKey, value: "zz");
        }, body: static (form, _) =>
        {
            CityRebellionEventLog log = new(null, holder: form.UI.Engine) { CityName = "Rodnes" };
            Assert.Equal("%d zo % zu", log.GetText());
        });

    [InstalledFact]
    public void PlayerPicksALanguageByItsNameAndTheGameKeepsItsOwnUntilTheNextStart()
    {
        WindowLayoutCheck.Boot(640, 480, loadSave: true, prepare: static (userDirectory, _) => CopyTestLanguage(userDirectory), body: static (form, _) =>
        {
            Assert.NotNull(SmallWindowTests.Map(form));
            GamePlayDialog dialog = OpenDialog(form);
            ComboBox box = (ComboBox)SmallSetupWindowTests.Find(dialog.Window, name: "LanguageCB");
            Label label = (Label)SmallSetupWindowTests.Find(dialog.Window, name: "LanguageLbl");
            Assert.Equal("Language", label.Text);
            Assert.Equal(["English", "Deutsch", "Fran\u00E7ais", "Italiano", "Espa\u00F1ol", "Zuzuri"], actual: Items(box));
            Assert.Equal(0, box.Selected);

            // Cancel changes nothing.
            Pick(form, box: box, row: 1);
            dialog.CancelClick();
            Assert.Equal("en", form.UI.Engine.Registry.ReadLanguageTag());

            dialog = OpenDialog(form);
            Assert.Equal(0, box.Selected);
            Pick(form, box: box, row: 5);
            dialog.OKBtnClick();
            Assert.Equal("zz", form.UI.Engine.Registry.ReadLanguageTag());
            Assert.Equal("en", LocalizationRuntime.RunningTag);
            CloseNotice(form, PortText.LanguageNextStart);

            // The same language again gives no message, and the language that runs needs no new start.
            dialog = OpenDialog(form);
            dialog.OKBtnClick();
            Assert.False(form.UI.MessageDialog.Window.Visible);
            dialog = OpenDialog(form);
            Pick(form, box: box, row: 0);
            dialog.OKBtnClick();
            Assert.Equal("en", form.UI.Engine.Registry.ReadLanguageTag());
            Assert.False(form.UI.MessageDialog.Window.Visible);

            // A password that did not change keeps its line above the one of the language.
            dialog = OpenDialog(form);
            Pick(form, box: box, row: 5);
            MessageDialog.ShowNotice(form.UI.MessageDialog, "", "Couldn't change password!");
            dialog.OKBtnClick();
            CloseNotice(form, "Couldn't change password!", PortText.LanguageNextStart);

            dialog = OpenDialog(form);
            Assert.Equal(5, box.Selected);
            Assert.Equal("Language", label.Text);
            dialog.CancelClick();
        });

        WindowLayoutCheck.Boot(640, 480, loadSave: true, prepare: static (userDirectory, settings) =>
        {
            CopyTestLanguage(userDirectory);
            settings.Write(LocalizationRuntime.LanguageTagKey, value: "zz");
        }, body: static (form, _) =>
        {
            Assert.NotNull(SmallWindowTests.Map(form));
            GamePlayDialog dialog = OpenDialog(form);
            Assert.Equal("Zungo", ((Label)SmallSetupWindowTests.Find(dialog.Window, name: "LanguageLbl")).Text);
            ComboBox box = (ComboBox)SmallSetupWindowTests.Find(dialog.Window, name: "LanguageCB");
            Assert.Equal("Zuzuri", box.Items[box.Selected]);
            Assert.Equal("Zolu", form.UI.Engine.TranslateResourceString("Close"));
            Pick(form, box: box, row: 1);
            dialog.OKBtnClick();
            Assert.Equal("de", form.UI.Engine.Registry.ReadLanguageTag());
            CloseNotice(form, "Zungo novu estu poste.");
        });
    }

    [InstalledFact]
    public void RowOfTheLanguageFitsEveryImageAndALongListScrolls()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, prepare: static (userDirectory, _) =>
        {
            CopyTestLanguage(userDirectory);
            foreach (string tag in new[] { "aa", "bb", "cc", "dd", "ee", "ff" })
            {
                DirectoryInfo folder = Directory.CreateDirectory(Path.Combine(userDirectory, "Text", tag));
                File.WriteAllText(Path.Combine(folder.FullName, "a.po"), contents: "msgid \"One\"\nmsgstr \"1\"\n");
            }
        }, body: static (form, _) =>
        {
            Assert.NotNull(SmallWindowTests.Map(form));
            foreach ((int width, int height) in (ReadOnlySpan<(int, int)>)[(640, 480), .. WindowLayoutCheck.SmallImages])
            {
                WindowLayoutCheck.Resize(form, width, height);
                GamePlayDialog dialog = OpenDialog(form);
                WindowLayoutCheck.Draw(form, pictureName: "language-row");
                // The two buttons of the original stand on the ends of its ornament.
                Assert.DoesNotContain(WindowLayoutCheck.Faults(form, window: dialog.Window), fault => !fault.Contains("/TCeltL", comparisonType: StringComparison.Ordinal));
                Label label = (Label)SmallSetupWindowTests.Find(dialog.Window, name: "LanguageLbl");
                ComboBox box = (ComboBox)SmallSetupWindowTests.Find(dialog.Window, name: "LanguageCB");
                foreach (string text in new[] { "Language", "Sprache", "Langue", "Lingua", "Idioma" })
                {
                    Assert.True(label.WinLeft + label.Font.GetTextWidth(text) <= label.Window.WinWidth, userMessage: text);
                }

                int fieldHeight = box.WinHeight;
                SmallWindowTests.Tap(form, control: box);
                Assert.True(box.WinHeight > fieldHeight);
                Assert.True(box.AbsoluteTop >= 0 && box.AbsoluteTop + box.WinHeight <= height);
                Assert.NotNull(box.VerticalScrollBar);
                Assert.True(box.VerticalScrollBar.Visible);
                box.VerticalScrollBar.SetPosition(box.VerticalScrollBar.Max);
                TitleSceneSizeTests.Step(form);
                WindowLayoutCheck.Draw(form, pictureName: "language-list");
                // The last row of the list is the last language.
                SmallWindowTests.Click(form, box.AbsoluteLeft + 20, box.AbsoluteTop + box.WinHeight - 8);
                Assert.Equal("Zuzuri", box.Items[box.Selected]);
                dialog.CancelClick();
            }
        });

    private static GamePlayDialog OpenDialog(MainForm form)
    {
        Menu menu = (Menu)form.UI.PopupWindows.FindComponent("SettingsMenu")!;
        menu.SelectedItem = 2;
        form.UI.PopupWindows.SettingsMenuSelect(menu);
        TitleSceneSizeTests.Step(form);
        Assert.True(form.UI.GamePlayDialog.Window.Visible);
        return form.UI.GamePlayDialog;
    }

    private static void CloseNotice(MainForm form, params ReadOnlySpan<string> text)
    {
        TitleSceneSizeTests.Step(form);
        WindowLayoutCheck.Draw(form, pictureName: "language-notice");
        MessageDialog dialog = form.UI.MessageDialog;
        Assert.True(dialog.Window.Visible);
        Assert.Equal(["", .. text], actual: dialog.MessageMemo.Items);
        SmallWindowTests.Tap(form, control: SmallSetupWindowTests.Find(dialog.Window, name: "OKBtn"));
        Assert.False(dialog.Window.Visible);
    }

    private static void Pick(MainForm form, ComboBox box, int row)
    {
        int fieldHeight = box.WinHeight;
        int top = box.AbsoluteTop;
        SmallWindowTests.Tap(form, control: box);
        int listTop = box.AbsoluteTop == top ? top + fieldHeight : box.AbsoluteTop;
        SmallWindowTests.Click(form, box.AbsoluteLeft + 20, listTop + box.ListBorderHeight + (row * box.ItemHeight) + (box.ItemHeight / 2));
        Assert.Equal(row, box.Selected);
    }

    private static string[] Items(ComboBox box) => [.. Enumerable.Range(0, count: box.Items.Count).Select(index => box.Items[index])];

    internal static void StartFirstScenario(MainForm form)
    {
        SmallWindowTests.OpenFiles(form);
        FileDialogWindow files = form.UI.FileDialogWindow;
        SmallWindowTests.Click(form, files.FileList.AbsoluteLeft + 20, files.FileList.AbsoluteTop + (files.FileList.ItemHeight * 3 / 2));
        SmallWindowTests.Tap(form, control: files.OpenButton);
        Assert.True(form.UI.ScenarioSetup.ScenarioSetupPanel.Visible);
        form.UI.ScenarioSetup.StartBtnClick();
        for (int i = 0; i < 400 && (form.UI.Engine.StrategicMapOrNull?.Day ?? 0) == 0; i++)
        {
            TitleSceneSizeTests.Step(form);
        }
    }

    // Every text of every control, also one of a property that the translator does not know. A text of a form is a row of
    // AoW.mld with the form and the control as its place.
    private void CheckForms(UIContext ui)
    {
        HashSet<(string Form, string Component, string Text)> untranslated = [.. Entries("AoW").Where(entry => HasLetter(entry.Native)).Select(entry => (entry.Form, entry.Component, entry.Native))];
        List<string> faults = [];
        int markedCount = 0;
        FieldInfo field = typeof(UIContext).GetField(name: "_modules", bindingAttr: BindingFlags.Instance | BindingFlags.NonPublic)!;
        foreach (Component module in ((IEnumerable<DataModule?>)field.GetValue(ui)!).OfType<Component>())
        {
            string form = NameTable.Delphi(module.GetType());
            foreach (Component component in Descendants(module))
            {
                string name = component == module ? "" : component.Name;
                foreach (PropertyInfo property in component.GetType().GetProperties())
                {
                    foreach (string line in Lines(component, property))
                    {
                        if (untranslated.Contains((form, name, line.Replace("\n", newValue: "<eol>"))))
                        {
                            faults.Add($"{form}/{name}.{property.Name}: {line}");
                        }
                        else if (line.StartsWith(StartMark))
                        {
                            markedCount++;
                        }
                    }
                }
            }
        }

        output.WriteLine($"{markedCount} lines of the forms are in the language");
        Assert.True(faults.Count == 0, userMessage: string.Join('\n', values: faults));
        Assert.True(markedCount >= 900, userMessage: $"{markedCount} lines");
    }

    private static IEnumerable<string> Lines(Component component, PropertyInfo property)
        => property.Name == nameof(Component.Name) || property.GetIndexParameters().Length != 0 || !property.CanRead ? []
            : property.PropertyType == typeof(string) ? [(string?)property.GetValue(component) ?? ""]
            : property.PropertyType.IsAssignableTo(typeof(DelphiStringCollection)) ? property.GetValue(component) is DelphiStringCollection lines ? lines : []
            : [];

    private void CheckTree(EngineObject root, string domain, int minimumCount)
    {
        HashSet<string> untranslated = [.. Texts(domain).Where(HasLetter)];
        TextCollector collector = new(root.Engine);
        collector.Object(root, id: 0);
        // The names of the leaders come from the setup screen, and that screen reads the map without a translation.
        string[] faults = [.. collector.Texts.Where(text => untranslated.Contains(text.Text) && !text.Place.StartsWith("Leader.", comparisonType: StringComparison.Ordinal)).Select(text => $"{text.Place}: {text.Text}")];
        int markedCount = collector.Texts.Count(text => text.Text.StartsWith(StartMark));
        output.WriteLine($"{markedCount} texts of {domain} are in the language");
        Assert.True(faults.Length == 0, userMessage: string.Join('\n', values: faults));
        Assert.True(markedCount >= minimumCount, userMessage: $"{markedCount} texts");
    }

    private static IEnumerable<Component> Descendants(Component component)
    {
        yield return component;
        for (int index = 0; index < component.ComponentCount; index++)
        {
            foreach (Component child in Descendants(component.Components[index]))
            {
                yield return child;
            }
        }
    }

    private static bool HasLetter(string text) => text.Any(char.IsLetter);

    private static string Marked(string text) => $"{StartMark}{text}{EndMark}";

    private static StrategicMap Preview(GameEngine engine, string fileName)
    {
        (StrategicMap? preview, FileLogRecord? refusal) = engine.CreatePreviewHsm<StrategicMap>(engine.StartupDirectory + fileName, profile: GameProfile.WorldMap);
        Assert.Null(refusal);
        Assert.NotNull(preview);
        return preview;
    }

    // Reads the file of the game without the code of the game that picks and opens a dictionary.
    private static string Shipped(string domain, string language, string text)
    {
        MldDictionary dictionary = Read(domain);
        int column = dictionary.Languages.ToList().FindIndex(candidate => candidate.EnglishName.StartsWith(language, comparisonType: StringComparison.Ordinal));
        Assert.True(column > 0, userMessage: language);
        string? translation = dictionary.Entries.FirstOrDefault(entry => entry.Native == text)?.Translations[column - 1];
        return string.IsNullOrEmpty(translation) ? text : translation;
    }

    private static IEnumerable<string> Texts(string domain) => Entries(domain).Select(entry => entry.Native).Where(text => text.Length != 0).Distinct();

    private static IReadOnlyList<MldEntry> Entries(string domain) => Read(domain).Entries;

    private static MldDictionary Read(string domain)
    {
        using FileStream stream = File.OpenRead(Path.Combine(InstalledSave.Root, "Dict", $"{domain}.mld"));
        MldDictionary dictionary = new();
        dictionary.Read(stream);
        return dictionary;
    }

    private static void CopyTestLanguage(string userDirectory)
    {
        string source = Path.Combine(TestData.Directory ?? throw new DirectoryNotFoundException(TestData.MissingRootMessage), "language", "zz");
        string folder = Path.Combine(userDirectory, "Text", "zz");
        _ = Directory.CreateDirectory(folder);
        foreach (string file in Directory.EnumerateFiles(source))
        {
            File.Copy(file, destFileName: Path.Combine(folder, Path.GetFileName(file)));
        }
    }

    private static void WriteMarkedLanguage(string userDirectory, ISettingsStore settings)
    {
        string folder = Path.Combine(userDirectory, "Text", MarkedTag);
        _ = Directory.CreateDirectory(folder);
        for (int i = 0; i < s_domains.Length; i++)
        {
            StringBuilder file = new();
            foreach (MldEntry entry in Entries(s_domains[i]).Where(entry => entry.Native.Length != 0))
            {
                _ = file.Append("#: ").Append(s_domains[i]);
                if (entry.Form.Length != 0)
                {
                    _ = file.Append('/').Append(entry.Form).Append('/').Append(entry.Component);
                }

                _ = file.Append("\nmsgctxt \"").Append(entry.Index).Append("\"\nmsgid \"").Append(Quoted(entry.Native))
                    .Append("\"\nmsgstr \"").Append(Quoted(Marked(entry.Native))).Append("\"\n\n");
            }

            File.WriteAllText(Path.Combine(folder, $"{i + 1}-{s_domains[i]}.po"), contents: file.ToString());
        }

        settings.Write(LocalizationRuntime.LanguageTagKey, value: MarkedTag);
    }

    private static string Quoted(string text)
        => text.Replace("<eol>", newValue: "\n").Replace("\\", newValue: "\\\\").Replace("\"", newValue: "\\\"").Replace("\n", newValue: "\\n").Replace("\t", newValue: "\\t");

    // Visits what the translation visits.
    private sealed class TextCollector(GameEngine engine) : TranslateVisit(engine)
    {
        public List<(string Place, string Text)> Texts { get; } = [];

        public override void TranslateString(EngineObject holder, string member, ref string value)
            => Texts.Add(($"{holder.GetType().Name}.{member}", value));

        public override void TranslateStrings(EngineObject holder, string member, DelphiStringCollection lines)
            => Texts.Add(($"{holder.GetType().Name}.{member}", string.Join(separator: "<eol>", values: lines)));
    }
}
