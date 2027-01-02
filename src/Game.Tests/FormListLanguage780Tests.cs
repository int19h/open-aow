using System.Buffers.Binary;
using System.Reflection;
using System.Text;
using Aow.Engine;
using Aow.Formats.Texts;
using Aow.Game.Draw.Images;
using Aow.Game.Layout;
using Aow.Game.Session;
using Aow.Game.Text;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Rtl.Localize;

namespace Aow.Game.Tests;

// Issue 780. A form list is looked up one line at a time.
[Collection("Engine")]
[EngineState]
public sealed class FormListLanguage780Tests
{
    private const string Website = "Website";

    [Fact]
    public void AFormLineKeepsALineFeedInsideThatLine()
        => Assert.Equal(["a\r\nb"], MemoLines(["source"], ("source", "a\r\nb")));

    [Fact]
    public void AFormLineKeepsTheEndOfLineMarkInsideThatLine()
        => Assert.Equal(["a<eol>b"], MemoLines(["source"], ("source", "a<eol>b")));

    [Fact]
    public void TwoFormLinesAreTwoLookups()
        => Assert.Equal(["alpha", "beta"], MemoLines(["left", "right"], ("left", "alpha"), ("right", "beta")));

    [Fact]
    public void AnUnknownFormLineStays()
        => Assert.Equal(["alpha", "plain"], MemoLines(["left", "plain"], ("left", "alpha")));

    [Fact]
    public void AnEmptyFormLineStaysEmpty()
        => Assert.Equal(["alpha", ""], MemoLines(["left", ""], ("left", "alpha")));

    [Fact]
    public void AMenuListUsesTheSameLineRule()
    {
        using Menu menu = new(owner: null);
        menu.Name = "HelpMenu";
        _ = menu.Items.Add("left");
        _ = menu.Items.Add("right");
        Translate(menu, ("left", "alpha"), ("right", "beta\r\n"));
        Assert.Equal(["alpha", "beta\r\n"], Lines(menu.Items));
    }

    [Fact]
    public void AMenuBarListUsesTheSameLineRule()
    {
        using Component owner = new();
        using MenuBar bar = new(owner);
        bar.Name = "StartMenuBar";
        _ = bar.Items.Add("left");
        _ = bar.Items.Add(" ");
        Translate(bar, ("left", "alpha"));
        Assert.Equal(["alpha", " "], Lines(bar.Items));
    }

    [InstalledDictionaryFact("AoW.mld")]
    public void MenusAndFactionLinesFollowTheDictionaryInEveryLanguage()
    {
        using FormHost host = new();
        IFileSystem previousFiles = RtlHost.Files;
        MldDictionary dictionary = OpenDictionary();
        Assert.True(dictionary.IsOpen);
        try
        {
            string popupForm = NameTable.Delphi(host.Popups.GetType());
            string factionForm = NameTable.Delphi(host.Faction.GetType());
            Dictionary<string, string[]> menus = Snapshot(host.Popups);
            Dictionary<string, string[]> faction = Snapshot(host.Faction);
            Assert.Equal("General Interface", menus["HelpMenu"][0]);
            Assert.Equal(Website, menus["HelpMenu"][2]);
            Assert.Equal(Website, menus["TCHelpMenu"][2]);
            Assert.Contains(string.Empty, collection: faction["LText"]);
            IvCustomTranslator popups = TranslatorFor(host.Popups, dictionary);
            IvCustomTranslator factions = TranslatorFor(host.Faction, dictionary);
            foreach (GameSettings.Language language in Languages())
            {
                int column = LocalizationLanguage.Column((int)language);
                popups.Language = column;
                factions.Language = column;
                popups.Translate(host.Popups);
                factions.Translate(host.Faction);
                AssertLines(dictionary, form: popupForm, expected: menus, module: host.Popups);
                AssertLines(dictionary, form: factionForm, expected: faction, module: host.Faction);
                if (language == GameSettings.Language.German)
                {
                    int bloodshed = Array.FindIndex(faction["LText"], line => line.Contains("bloodshed", comparisonType: StringComparison.Ordinal));
                    Assert.True(condition: bloodshed >= 0, userMessage: "The Keepers list has no bloodshed line.");
                    string translated = dictionary.TranslateContext(faction["LText"][bloodshed], form: factionForm, component: "LText");
                    Assert.False(translated.StartsWith('·'));
                    Assert.EndsWith(expectedEndString: "Konflikt ", actualString: translated);
                }
            }
        }
        finally
        {
            dictionary.Close();
            RtlHost.Files = previousFiles;
        }
    }

    [InstalledDictionaryFact("AoW.mld")]
    public void AGermanMenuClickKeepsTheIndexAndTheHelpHandler()
    {
        using FormHost host = new();
        IFileSystem previousFiles = RtlHost.Files;
        MldDictionary dictionary = OpenDictionary();
        Assert.True(dictionary.IsOpen);
        try
        {
            IvCustomTranslator translator = TranslatorFor(host.Popups, dictionary);
            translator.Language = LocalizationLanguage.Column((int)GameSettings.Language.German);
            translator.Translate(host.Popups);
            Menu help = host.Menu("HelpMenu");
            Assert.Equal(3, help.Items.Count);
            Assert.NotEqual("General Interface", help.Items[0]);
            Assert.Equal("Webseite", help.Items[2]);
            foreach (Menu menu in Children(host.Popups).OfType<Menu>())
            {
                // StartMenu.CheckMouseDown reads a frame picture before the item click. This host has no dragon frame.
                // Those two menus have no item handler. The picture boot clicks the menus that do.
                if (menu is StartMenu)
                {
                    continue;
                }

                ClearSelectionHandler(menu);
                for (int row = 0; row < menu.Items.Count; row++)
                {
                    ClickRow(menu, row);
                }
            }

            TextControl previous = EngineFixture.Engine.GamePack.TextControl;
            TextControl text = new(owner: null) { Holder = EngineFixture.Engine };
            try
            {
                foreach ((int id, string header) in new[] { (507, "Topic 507"), (500, "Topic 500") })
                {
                    TextControlItem item = text.New();
                    item.Id = id;
                    item.Text.Text = $"{header}\r\nBody {id}";
                }

                EngineFixture.Engine.GamePack.TextControl = text;
                HelpWindow window = host.Ui.Add(Populate(new HelpWindow(host.Ui)));
                RecordingShell shell = new();
                IShellService? previousShell = RtlHost.Shell;
                try
                {
                    RtlHost.Shell = shell;
                    help.SelectedItem = 0;
                    host.Popups.HelpMenuSelect(help);
                    Assert.True(window.MainWindow.Visible);
                    Assert.Equal("Topic 507", window.HeaderMemo.Items[0]);
                    Assert.Equal("Body 507", window.HelpMemo.Items[0]);
                    help.SelectedItem = 1;
                    host.Popups.HelpMenuSelect(help);
                    Assert.Equal("Topic 500", window.HeaderMemo.Items[0]);
                    Assert.Equal("Body 500", window.HelpMemo.Items[0]);
                    help.SelectedItem = 2;
                    host.Popups.HelpMenuSelect(help);
                    Assert.Equal([PopupWindows.ProjectWebsiteUrl], shell.Urls);
                }
                finally
                {
                    RtlHost.Shell = previousShell;
                }
            }
            finally
            {
                EngineFixture.Engine.GamePack.TextControl = previous;
                text.Dispose();
            }
        }
        finally
        {
            dictionary.Close();
            RtlHost.Files = previousFiles;
        }
    }

    [Fact]
    public void EachPortFormLineHasAnExactTranslationAtItsOwnPlace()
    {
        using AllFormHost host = new();
        List<FormList> lists = FormLists(host.Modules);
        // A port text stands in a list of a form or is the whole text of a label.
        List<(TextPlace Place, string Text)> lines =
        [
            .. lists.SelectMany(list => list.Lines.Select(line => (new TextPlace("AoW", Form: NameTable.Delphi(list.Module.GetType()), Component: list.Component.Name), line))),
            .. host.Modules.SelectMany(module => Enumerable.Range(0, count: module.ComponentCount).Select(index => module.Components[index]).OfType<Label>()
                .Select(label => (new TextPlace("AoW", Form: NameTable.Delphi(module.GetType()), Component: label.Name), label.Text))),
        ];
        string[] texts = [.. TextCatalogTests.PortConstants().Values];
        foreach (string tag in new[] { "en", "de", "fr", "it", "es" })
        {
            PoFile file = EmbeddedTexts.Read(tag);
            foreach (TextEntry entry in file.Entries)
            {
                foreach (string reference in entry.References.Where(reference => reference.StartsWith("AoW/", comparisonType: StringComparison.Ordinal)))
                {
                    Assert.Contains(reference, collection: lines.Where(line => line.Text == entry.Text).Select(line => line.Place.Reference));
                }
            }

            if (tag == "en")
            {
                continue;
            }

            foreach (string text in texts)
            {
                TextEntry entry = Assert.Single(file.Entries, entry => entry.Text == text);
                // A later domain translation exposes a lookup that missed the exact place.
                TextCatalog catalog = new([entry, new(text, Translation: "domain", References: ["AoW"], Flags: [])]);
                foreach ((TextPlace place, _) in lines.Where(line => line.Text == text))
                {
                    Assert.Equal(entry.Translation, catalog.Translate(text, place: place));
                }
            }
        }
    }

    [InstalledDictionaryFact("AoW.mld")]
    public void EveryFormListFollowsItsDictionaryLine()
    {
        using AllFormHost host = new();
        IFileSystem previousFiles = RtlHost.Files;
        MldDictionary dictionary = OpenDictionary();
        Assert.True(dictionary.IsOpen);
        List<ModuleTranslator> translators = [];
        try
        {
            Dictionary<string, MldEntry> entries = ContextEntries(dictionary);
            List<FormList> lists = FormLists(host.Modules);
            Assert.Contains(lists, list => list.Component is TabPanel);
            Assert.Contains(lists, list => list.Component is ComboBox);
            Assert.Contains(lists, list => list.Component is Menu or MenuBar);
            Assert.Contains(lists, list => list.Component is Memo);
            Assert.Contains(lists, list => list.PropertyName == "ToolTipText");
            Assert.True(lists.Count >= 400, userMessage: $"{lists.Count} lists");
            foreach (Component module in host.Modules)
            {
                if (!Children(module).OfType<IvCustomTranslator>().Any())
                {
                    continue;
                }

                translators.Add(new ModuleTranslator(TranslatorFor(module, dictionary), module));
            }

            foreach (GameSettings.Language language in Languages())
            {
                int column = LocalizationLanguage.Column((int)language);
                foreach (ModuleTranslator pair in translators)
                {
                    pair.Translator.Language = column;
                    pair.Translator.Translate(pair.Module);
                }

                List<string> faults = [];
                foreach (FormList list in lists)
                {
                    string form = NameTable.Delphi(list.Module.GetType());
                    string componentName = ReferenceEquals(list.Component, list.Module) ? "" : list.Component.Name;
                    string[] actual = ReadLines(list.Component, list.PropertyName);
                    if (actual.Length != list.Lines.Length)
                    {
                        faults.Add($"{form}.{componentName}.{list.PropertyName} has {actual.Length} lines and the form has {list.Lines.Length}");
                        continue;
                    }

                    for (int line = 0; line < list.Lines.Length; line++)
                    {
                        string expected = ExpectedLine(entries, source: list.Lines[line], form, component: componentName, column: column);
                        if (actual[line] != expected)
                        {
                            faults.Add($"{language} {form}.{componentName}.{list.PropertyName}[{line}] \"{actual[line]}\" dictionary \"{expected}\"");
                        }
                    }
                }

                Assert.True(faults.Count == 0, userMessage: string.Join('\n', values: faults));
            }
        }
        finally
        {
            foreach (ModuleTranslator pair in translators)
            {
                pair.Translator.Dispose();
            }

            dictionary.Close();
            RtlHost.Files = previousFiles;
        }
    }

    private static Dictionary<string, MldEntry> ContextEntries(MldDictionary dictionary)
    {
        Dictionary<string, MldEntry> entries = [];
        foreach (MldEntry entry in dictionary.Entries)
        {
            string key = entry.Native + "\u007f" + entry.Form + entry.Component;
            Assert.True(entries.TryAdd(key, entry), userMessage: $"Two entries for {entry.Form}.{entry.Component}");
        }

        return entries;
    }

    // The line the file stores for this form and component. This does not call TranslateContext.
    private static string ExpectedLine(Dictionary<string, MldEntry> entries, string source, string form, string component, int column)
    {
        if (PortLine(source, form: form, component: component, column: column) is { } translation)
        {
            return translation;
        }

        if (source.Length == 0 || !entries.TryGetValue(source + "\u007f" + form + component, out MldEntry? entry))
        {
            return source;
        }

        if (column <= 0 || column > entry.Translations.Count)
        {
            return source;
        }

        string translated = entry.Translations[column - 1];
        return translated.Length == 0 ? source : translated;
    }

    // Column order is English, German, French, Italian, Spanish.
    internal static string? PortLine(string source, string form, string component, int column)
        => (form, component, source) switch
        {
            ("TPopupWindows", "EndMenu", "Exit to Desktop") => column switch
            {
                2 => "Zurück zum Desktop",
                3 => "Revenir au bureau",
                4 => "Torna al desktop",
                5 => "Salir al escritorio",
                _ => source,
            },
            ("TPopupWindows", "HelpMenu" or "TCHelpMenu", Website) => column switch
            {
                2 => "Webseite",
                3 => "Site web",
                4 => "Sito web",
                5 => "Sitio web",
                _ => source,
            },
            ("TGamePlayDlg", "LanguageLbl", PortText.Language) => column switch
            {
                2 => "Sprache",
                3 => "Langue",
                4 => "Lingua",
                5 => "Idioma",
                _ => source,
            },
            ("TUnitWindow", "GroundL", PortText.PreviousGroundItems) => column switch
            {
                2 => "Zeigt die vorherigen Gegenstände auf dem Boden.",
                3 => "Affiche les articles précédents sur le sol.",
                4 => "Mostra gli oggetti precedenti a terra.",
                5 => "Muestra los elementos anteriores en el suelo.",
                _ => source,
            },
            ("TUnitWindow", "GroundR", PortText.NextGroundItems) => column switch
            {
                2 => "Zeigt die nächsten Gegenstände auf dem Boden.",
                3 => "Affiche les articles suivants sur le sol.",
                4 => "Mostra gli oggetti successivi a terra.",
                5 => "Muestra los elementos siguientes en el suelo.",
                _ => source,
            },
            // The queue copied the sentence of the ability list. English shows the repair too.
            ("TCityScreen" or "TProductionScreen", "QueueLB", "Lists unit's abilities") => column switch
            {
                2 => "Zeigt die Produktionswarteschlange.",
                3 => "Affiche la file de production.",
                4 => "Mostra la coda di produzione.",
                5 => "Muestra la cola de producción.",
                _ => "Shows the production queue.",
            },
            ("TVideoDialog", "ResSwLbl", "Full Screen") => column switch
            {
                2 => "Vollbild",
                3 => "Plein écran",
                4 => "Schermo intero",
                5 => "Pantalla completa",
                _ => source,
            },
            ("TVideoDialog", "LargeTitleLbl", "Large Title Screen") => column switch
            {
                2 => "Großer Titelbildschirm",
                3 => "Grand écran de titre",
                4 => "Schermata del titolo grande",
                5 => "Pantalla de título grande",
                _ => source,
            },
            ("TVideoDialog", "LargeTitleCB", "In full screen, the title screen is as large as it fits. Otherwise it has the same scale as the game.") => column switch
            {
                2 => "Im Vollbild ist der Titelbildschirm so groß wie möglich. Andernfalls hat er dieselbe Skalierung wie das Spiel.",
                3 => "En plein écran, l’écran de titre est aussi grand que possible. Sinon, il utilise la même échelle que le jeu.",
                4 => "A schermo intero, la schermata del titolo è più grande possibile. Altrimenti usa la stessa scala del gioco.",
                5 => "A pantalla completa, la pantalla de título es tan grande como cabe. En caso contrario, usa la misma escala que el juego.",
                _ => source,
            },
            ("TVideoDialog", "VideoLbl", "Scaling") => column switch
            {
                2 => "Skalierung",
                3 => "Mise à l’échelle",
                4 => "Ridimensionamento",
                5 => "Escalado",
                _ => source,
            },
            ("TVideoDialog", "ResCB", "Shows the game on the whole desktop instead of in a window.") => column switch
            {
                2 => "Zeigt das Spiel auf dem gesamten Desktop statt in einem Fenster.",
                3 => "Affiche le jeu sur tout le bureau au lieu d’une fenêtre.",
                4 => "Mostra il gioco sull’intero desktop invece che in una finestra.",
                5 => "Muestra el juego en todo el escritorio en lugar de en una ventana.",
                _ => source,
            },
            _ => null,
        };

    private static List<FormList> FormLists(IReadOnlyList<Component> modules)
    {
        List<FormList> lists = [];
        foreach (Component module in modules)
        {
            CollectLists(module, component: module, lists);
        }

        return lists;
    }

    private static void CollectLists(Component module, Component component, List<FormList> lists)
    {
        ReadList(module, component, propertyName: "Items", lists);
        ReadList(module, component, propertyName: "ToolTipText", lists);
        for (int index = 0; index < component.ComponentCount; index++)
        {
            CollectLists(module, component: component.Components[index], lists);
        }
    }

    private static void ReadList(Component module, Component component, string propertyName, List<FormList> lists)
    {
        string[] lines = ReadLines(component, propertyName);
        if (lines.Length > 0)
        {
            lists.Add(new FormList(module, component, propertyName, lines));
        }
    }

    private static string[] ReadLines(Component component, string propertyName)
    {
        PropertyInfo? property = DeclaredProperty(component.GetType(), propertyName);
        return property?.GetValue(component) is DelphiStringCollection lines ? Lines(lines) : [];
    }

    // ListBox<T> hides Items. GetProperty(name) is ambiguous, and the derived list is the one the control shows.
    private static PropertyInfo? DeclaredProperty(Type type, string propertyName)
    {
        for (Type? current = type; current is not null; current = current.BaseType)
        {
            PropertyInfo? declared = current.GetProperty(
                propertyName,
                bindingAttr: BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);
            if (declared is not null && declared.GetIndexParameters().Length == 0)
            {
                return declared;
            }
        }

        return null;
    }

    private readonly record struct FormList(Component Module, Component Component, string PropertyName, string[] Lines);

    private readonly record struct ModuleTranslator(IvCustomTranslator Translator, Component Module);

    private static void AssertLines(MldDictionary dictionary, string form, Dictionary<string, string[]> expected, Component module)
    {
        foreach ((string name, string[] english) in expected)
        {
            string[] actual = Lines(ListOf(module, name));
            Assert.Equal(english.Length, actual.Length);
            for (int line = 0; line < english.Length; line++)
            {
                string translated = PortLine(english[line], form: form, component: name, column: dictionary.Language)
                    ?? dictionary.TranslateContext(english[line], form, component: name);
                Assert.True(condition: actual[line] == translated, userMessage: $"{form}.{name} [{line}] {actual[line]} expected {translated}");
            }
        }
    }

    private static Dictionary<string, string[]> Snapshot(Component module)
    {
        Dictionary<string, string[]> lines = [];
        foreach (Component component in Children(module))
        {
            if (component is Menu or Memo && component.Name.Length > 0)
            {
                lines.Add(component.Name, Lines(ListOf(module, component.Name)));
            }
        }

        return lines;
    }

    private static DelphiStringCollection ListOf(Component module, string name)
    {
        Component component = Children(module).Single(candidate => candidate.Name == name);
        return component switch
        {
            Menu menu => menu.Items,
            Memo memo => memo.Items,
            _ => throw new InvalidOperationException($"{name} has no form list."),
        };
    }

    private static IvCustomTranslator TranslatorFor(Component module, MldDictionary dictionary)
    {
        IvCustomTranslator layout = Children(module).OfType<IvCustomTranslator>().Single();
        IvCustomTranslator translator = new() { Dictionary = dictionary, Language = 1 };
        foreach (TranslationTarget target in layout.TargetsData)
        {
            translator.TargetsData.Add(target);
        }

        return translator;
    }

    private static MldDictionary OpenDictionary()
    {
        // SetLanguage opens the file again. The fixture file system rejects the installed game.
        RtlHost.Files = new PhysicalFileSystem();
        MldDictionary dictionary = new();
        dictionary.Open(Path.Combine(InstalledSave.Root, "Dict", "AoW.mld"));
        return dictionary;
    }

    private static GameSettings.Language[] Languages() => [
        GameSettings.Language.English,
        GameSettings.Language.German,
        GameSettings.Language.French,
        GameSettings.Language.Spanish,
        GameSettings.Language.Italian,
    ];

    private static void ClearSelectionHandler(Menu menu)
    {
        FieldInfo field = typeof(Menu).GetField(nameof(Menu.ItemSelected), bindingAttr: BindingFlags.Instance | BindingFlags.NonPublic)!;
        field.SetValue(menu, value: null);
    }

    private static void ClickRow(Menu menu, int row)
    {
        menu.IsHidden = false;
        menu.SetVisibleWithoutUpdate(true);
        menu.SetWinLeftWithoutInvalidate(0);
        menu.SetWinTopWithoutInvalidate(0);
        menu.SetWinWidthWithoutInvalidate(200);
        menu.SetWinHeightWithoutInvalidate(400);
        PropertyInfo highlighted = typeof(Menu).GetProperty(nameof(Menu.Highlighted))!;
        _ = highlighted.GetSetMethod(nonPublic: true)!.Invoke(menu, parameters: [row]);
        Assert.Equal(row, actual: menu.Highlighted);
        menu.CheckMouseDown(MouseButton.Left, shift: default, x: 20, y: 20);
        Assert.True(
            menu.SelectedItem == row,
            userMessage: $"{menu.Name} selected {menu.SelectedItem} highlight {menu.Highlighted} handled {menu.Handled} visible {menu.Visible} at {menu.WinLeft},{menu.WinTop} {menu.WinWidth}x{menu.WinHeight}");
    }

    private static string[] MemoLines(string[] items, params (string Source, string Translated)[] entries)
    {
        using Memo memo = new(owner: null);
        memo.Name = "LText";
        foreach (string item in items)
        {
            _ = memo.Items.Add(item);
        }

        Translate(memo, entries);
        return Lines(memo.Items);
    }

    private static void Translate(Component module, params (string Source, string Translated)[] entries)
    {
        MldDictionary dictionary = SampleDictionary(entries);
        using IvCustomTranslator translator = new(module) { Dictionary = dictionary, Language = 1 };
        translator.TargetsData.Add(new TranslationTarget("", PropertyName: "Items"));
        translator.Translate(module);
    }

    internal static MldDictionary SampleDictionary(params (string Source, string Translated)[] entries)
    {
        using MemoryStream stream = new();
        using (BinaryWriter writer = new(stream, encoding: Encoding.ASCII, leaveOpen: true))
        {
            WriteDictionary(writer, entries);
        }

        stream.Position = 0;
        MldDictionary dictionary = new();
        dictionary.Read(stream);
        return dictionary;
    }

    private static void WriteDictionary(BinaryWriter writer, (string Source, string Translated)[] entries)
    {
        byte[] header = new byte[42];
        "MLD\x03"u8.CopyTo(header);
        header[4] = header[5] = header[6] = 1;
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(12), value: 3);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(14), value: 42);
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(18), value: (ushort)entries.Length);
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
            writer.Write((ushort)1252);
            writer.Write((byte)0);
            writer.Write((ushort)0);
            writer.Write((ushort)0);
            writer.Write((ushort)0);
            writer.Write((byte)0);
        }

        foreach ((string source, string translated) in entries)
        {
            Text(source);
            Text("");
            Text("");
            Text(translated);
            Text("");
        }

        void Text(string value)
        {
            byte[] bytes = Encoding.ASCII.GetBytes(value);
            writer.Write((ushort)bytes.Length);
            writer.Write(bytes);
        }
    }

    private static IEnumerable<Component> Children(Component module)
        => Enumerable.Range(0, count: module.ComponentCount).Select(index => module.Components[index]);

    private static string[] Lines(DelphiStringCollection lines)
        => [.. Enumerable.Range(0, count: lines.Count).Select(index => lines[index])];

    private static T Populate<T>(T module) where T : Component
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        foreach (PropertyInfo property in typeof(T).GetProperties(flags))
        {
            if (!property.PropertyType.IsSubclassOf(typeof(Component)))
            {
                continue;
            }

            if (property.GetSetMethod(nonPublic: true) is not { IsPublic: false } setter)
            {
                continue;
            }

            if (property.PropertyType.GetConstructor([typeof(Component)]) is not { } constructor)
            {
                continue;
            }

            _ = setter.Invoke(module, parameters: [constructor.Invoke([module])]);
        }

        return module;
    }

    private sealed class FormHost : IDisposable
    {
        public UIContext Ui { get; } = new(EngineFixture.Engine);

        public FormHost()
        {
            string previousImagePath = ImageLibraries.BaseImageLibraryPath;
            Action<string> previousMessage = LegacyApplication.MessageHandler;
            try
            {
                LegacyApplication.MessageHandler = static _ => { };
                ImageLibraries.BaseImageLibraryPath = EngineFixture.Root + Path.DirectorySeparatorChar;
                LayoutSession session = new();
                _ = Ui.Load(session, module: new UIGraphics());
                _ = Ui.Load(session, module: new UIFonts());
                _ = Ui.Load(session, module: new General(Ui));
                _ = Ui.Load(session, module: new TitleWindow(Ui));
                Popups = Ui.Load(session, module: new PopupWindows(Ui));
                Faction = Ui.Load(session, module: new FactionSelectionWindow(Ui));
            }
            catch
            {
                Dispose();
                throw;
            }
            finally
            {
                ImageLibraries.BaseImageLibraryPath = previousImagePath;
                LegacyApplication.MessageHandler = previousMessage;
            }
        }

        public PopupWindows Popups { get; }

        public FactionSelectionWindow Faction { get; }

        public Menu Menu(string name) => Children(Popups).OfType<Menu>().Single(menu => menu.Name == name);

        public void Dispose()
        {
            Ui.Find<FactionSelectionWindow>()?.Dispose();
            Ui.Find<PopupWindows>()?.Dispose();
            Ui.Find<TitleWindow>()?.Dispose();
            Ui.Find<General>()?.Dispose();
        }
    }

    // The 77 modules, in the startup order, with no session.Complete, so the lists stay in English.
    private sealed class AllFormHost : IDisposable
    {
        private readonly List<Component> _modules = [];

        // The world map gives these classes to the engine that all tests share. Another test can leave them there.
        private static readonly EngineClass[] s_worldMapClasses = [EngineClass.Of<CampaignScenarioPage>(), EngineClass.Of<WorldMapCampaignScenario>(), EngineClass.Of<WorldMapCampaign>()];
        private readonly EngineClass[] _earlierClasses = [.. s_worldMapClasses.Where(EngineFixture.Engine.EngineClasses.Contains)];

        public AllFormHost()
        {
            EngineFixture.Engine.UnregisterEngineClasses(s_worldMapClasses);
            string previousImagePath = ImageLibraries.BaseImageLibraryPath;
            Action<string> previousMessage = LegacyApplication.MessageHandler;
            try
            {
                LegacyApplication.MessageHandler = static _ => { };
                ImageLibraries.BaseImageLibraryPath = EngineFixture.Root + Path.DirectorySeparatorChar;
                LayoutSession session = new();
                Load(session, module: new UIGraphics());
                Load(session, module: new UIFonts());
                Load(session, module: new General(Ui));
                Load(session, module: new TargetSelectionDialog(Ui));
                Load(session, module: new SetupEvents(Ui));
                Load(session, module: new MapEvents(Ui));
                Load(session, module: new CombatMapEvents(Ui));
                Load(session, module: new TitleWindow(Ui));
                Load(session, module: new PopupWindows(Ui));
                Load(session, module: new TaskBar(Ui));
                Load(session, module: new ScannerWindow(Ui));
                Load(session, module: new MapWindow(Ui));
                Load(session, module: new InfoWindow(Ui));
                Load(session, module: new ConfirmationDialog(Ui));
                Load(session, module: new ControlWindow(Ui));
                Load(session, module: new UnitBanner(Ui));
                Load(session, module: new UnitWindow(Ui));
                Load(session, module: new ChatWindow(Ui));
                Load(session, module: new MultiWindow(Ui));
                Load(session, module: new FileDialogWindow(Ui));
                Load(session, module: new PlayerInfoWindow(Ui));
                Load(session, module: new ProgressDialog(Ui));
                Load(session, module: new SoundDialog(Ui));
                Load(session, module: new VideoDialog(Ui));
                Load(session, module: new FastBattleWindow(Ui));
                Load(session, module: new PyreScreen(Ui));
                Load(session, module: new NewTurnDialog(Ui));
                Load(session, module: new ArmyEventDialog(Ui));
                Load(session, module: new CityJoinDialog(Ui));
                Load(session, module: new ItemBanner(Ui));
                Load(session, module: new CityRebelDialog(Ui));
                Load(session, module: new FactionSelectionWindow(Ui));
                Load(session, module: new MessageReceiveDialog(Ui));
                Load(session, module: new HeroInfoDialog(Ui));
                Load(session, module: new PartyJoinDialog(Ui));
                Load(session, module: new ArmyInfoDialog(Ui));
                Load(session, module: new WorldMap(Ui));
                Load(session, module: new CombatUnitInfo(Ui));
                Load(session, module: new CombatScanner(Ui));
                Load(session, module: new ScenarioSetup(Ui));
                Load(session, module: new CombatChoice(Ui));
                Load(session, module: new RelationWindow(Ui));
                Load(session, module: new UnitSelectionDialog(Ui));
                Load(session, module: new ArenaDialog(Ui));
                Load(session, module: new ConstructDialog(Ui));
                Load(session, module: new MagicWindow(Ui));
                Load(session, module: new WizardsTowerDialog(Ui));
                Load(session, module: new PowerDialog(Ui));
                Load(session, module: new SpellBook(Ui));
                Load(session, module: new LeaderSetupWindow(Ui));
                Load(session, module: new CosmagicSurgeryDialog(Ui));
                Load(session, module: new HeroUpgradeDialog(Ui));
                Load(session, module: new EmailGameSettingsDialog(Ui));
                Load(session, module: new CastUnitSpellDialog(Ui));
                Load(session, module: new DisjunctionDialog(Ui));
                Load(session, module: new HeroJoinDialog(Ui));
                Load(session, module: new ResultsWindow(Ui));
                Load(session, module: new SynchronizeDialog(Ui));
                Load(session, module: new CityScreen(Ui));
                Load(session, module: new ProductionScreen(Ui));
                Load(session, module: new RealmWindow(Ui));
                Load(session, module: new CampaignTransferDialog(Ui));
                Load(session, module: new TitleScene(Ui));
                IntroScene intro = new(Ui);
                session.Load(intro, publish: static _ =>
                {
                });
                _ = Ui.Add(intro);
                _modules.Add(intro);
                Load(session, module: new SendEmailGameDialog(Ui));
                Load(session, module: new EmailSettingsDialog(Ui));
                Load(session, module: new Pop3Dialog(Ui));
                Load(session, module: new SmtpDialog(Ui));
                Load(session, module: new HelpWindow(Ui));
                Load(session, module: new CampaignJoinDialog(Ui));
                Load(session, module: new ItemsFoundDialog(Ui));
                Load(session, module: new GamePlayDialog(Ui));
                Load(session, module: new PasswordDialog(Ui));
                Load(session, module: new InfoBanner(Ui));
                Load(session, module: new MessageDialog(Ui));
                Load(session, module: new TutorialWindow(Ui));
                Load(session, module: new CampaignSettingsDialog(Ui));
            }
            catch
            {
                Dispose();
                throw;
            }
            finally
            {
                ImageLibraries.BaseImageLibraryPath = previousImagePath;
                LegacyApplication.MessageHandler = previousMessage;
            }
        }

        public UIContext Ui { get; } = new(EngineFixture.Engine);

        public IReadOnlyList<Component> Modules => _modules;

        public void Dispose()
        {
            for (int index = _modules.Count - 1; index >= 0; index--)
            {
                if (_modules[index] is UIGraphics or UIFonts)
                {
                    continue;
                }

                _modules[index].Dispose();
            }

            _modules.Clear();
            EngineFixture.Engine.UnregisterEngineClasses(s_worldMapClasses);
            EngineFixture.Engine.RegisterEngineClasses(_earlierClasses);
        }

        private void Load<T>(LayoutSession session, T module) where T : DataModule, ILayoutModule
        {
            _ = Ui.Load(session, module);
            _modules.Add(module);
        }
    }
}
