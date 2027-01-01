using Aow.Game.Draw.Images;
using Aow.Game.Layout;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Rtl.Localize;

namespace Aow.Game.Tests;

// Issue 777. The third item of both Help menus reads "Website" and opens the page of the project.
[Collection("Engine")]
[EngineState]
public sealed class HelpMenuWebsite777Tests
{
    private const string WebsiteUrl = "https://github.com/int19h/open-aow";

    [Theory]
    [InlineData("HelpMenu")]
    [InlineData("TCHelpMenu")]
    public void AClickOnTheThirdItemOpensTheWebsite(string menuName)
    {
        using MenuHost host = new();
        Menu menu = host.Menu(menuName);
        Assert.Equal(["General Interface", "Map Interface", "Website"], Texts(menu));
        IShellService? previousShell = RtlHost.Shell;
        RecordingShell shell = new();
        try
        {
            RtlHost.Shell = shell;
            menu.SetVisibleWithoutUpdate(true);
            menu.SetWinHeightWithoutInvalidate(100);
            typeof(Menu).GetProperty(nameof(Menu.Highlighted))!.SetValue(menu, value: 2);
            menu.CheckMouseDown(MouseButton.Left, shift: default, menu.WinLeft + 20, menu.WinTop + 60);
        }
        finally
        {
            RtlHost.Shell = previousShell;
        }

        Assert.Equal([WebsiteUrl], shell.Urls);
    }

    [InstalledDictionaryFact("AoW.mld")]
    public void TheThirdItemUsesTheTranslationOfWebsite()
    {
        using MenuHost host = new();
        IvCustomTranslator layoutTranslator = Components(host.Popups).OfType<IvCustomTranslator>().Single();
        MldDictionary dictionary = new();
        IFileSystem previousFiles = RtlHost.Files;
        try
        {
            // The files of the fixture end at its own folder, and the dictionary is in the installed game.
            RtlHost.Files = new PhysicalFileSystem();
            dictionary.Open(Path.Combine(InstalledSave.Root, "Dict", "AoW.mld"));
            using IvCustomTranslator translator = new() { Dictionary = dictionary };
            foreach (TranslationTarget target in layoutTranslator.TargetsData)
            {
                translator.TargetsData.Add(target);
            }

            for (int column = 1; column <= 5; column++)
            {
                translator.Language = column;
                translator.Translate(host.Popups);
                Assert.Equal(column, dictionary.Language);
                // The dictionary really translates in this language.
                Assert.Equal(expected: column == 1, actual: dictionary.Translate("General Interface") == "General Interface");
                foreach (string menuName in new[] { "HelpMenu", "TCHelpMenu" })
                {
                    string? expected = FormListLanguage780Tests.PortMenuLine("Website", form: "TPopupWindows", component: menuName, column: column);
                    Assert.Equal(expected, Texts(host.Menu(menuName))[2]);
                    Assert.Equal("Website", actual: dictionary.TranslateContext("Website", form: "TPopupWindows", component: menuName));
                }
            }
        }
        finally
        {
            dictionary.Close();
            RtlHost.Files = previousFiles;
        }
    }

    private static string[] Texts(Menu menu) => [.. Enumerable.Range(0, count: menu.Items.Count).Select(index => menu.Items[index])];

    private static IEnumerable<Component> Components(Component module)
        => Enumerable.Range(0, count: module.ComponentCount).Select(index => module.Components[index]);

    // The menus from their layout, with the modules the layout reads. A missing image library shows no message.
    private sealed class MenuHost : IDisposable
    {
        private readonly UIContext _ui = new(EngineFixture.Engine);

        public MenuHost()
        {
            string previousImagePath = ImageLibraries.BaseImageLibraryPath;
            Action<string> previousMessage = LegacyApplication.MessageHandler;
            try
            {
                LegacyApplication.MessageHandler = static _ => { };
                ImageLibraries.BaseImageLibraryPath = EngineFixture.Root + Path.DirectorySeparatorChar;
                LayoutSession session = new();
                _ = _ui.Load(session, module: new UIGraphics());
                _ = _ui.Load(session, module: new UIFonts());
                _ = _ui.Load(session, module: new General(_ui));
                Popups = _ui.Load(session, module: new PopupWindows(_ui));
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

        public Menu Menu(string name) => Components(Popups).OfType<Menu>().Single(menu => menu.Name == name);

        public void Dispose()
        {
            _ui.Find<PopupWindows>()?.Dispose();
            _ui.Find<General>()?.Dispose();
        }
    }
}
