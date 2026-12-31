using System.Buffers.Binary;
using System.Reflection;
using System.Text;
using Aow.Game.Draw.Images;
using Aow.Game.Layout;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Rtl.Localize;

namespace Aow.Game.Tests;

// Issue 780. A form list is looked up one line at a time. AoW.mld has one entry for each line.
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
            Assert.Equal(Website, help.Items[2]);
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

    private static void AssertLines(MldDictionary dictionary, string form, Dictionary<string, string[]> expected, Component module)
    {
        foreach ((string name, string[] english) in expected)
        {
            string[] actual = Lines(ListOf(module, name));
            Assert.Equal(english.Length, actual.Length);
            for (int line = 0; line < english.Length; line++)
            {
                string translated = dictionary.TranslateContext(english[line], form, component: name);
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
        menu.CheckMouseDown(MouseButton.Left, shift: default, X: 20, Y: 20);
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
        using MemoryStream stream = new();
        using (BinaryWriter writer = new(stream, encoding: Encoding.ASCII, leaveOpen: true))
        {
            WriteDictionary(writer, entries);
        }

        stream.Position = 0;
        MldDictionary dictionary = new();
        dictionary.Read(stream);
        using IvCustomTranslator translator = new(module) { Dictionary = dictionary, Language = 1 };
        translator.TargetsData.Add(new TranslationTarget("", PropertyName: "Items"));
        translator.Translate(module);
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
}
