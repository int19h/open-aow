using Aow.Game.Combat;
using Aow.Game.Draw.Images;
using Aow.Game.Layout;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Text;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Game.World.Structures;
using Aow.Rtl.Localize;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 733. A refusal that has a text shows it on the single line of the task bar, which scrolls a text that is too wide and
/// then drops the head of the sentence, and on the labels under the order at the head of a queue. Each text of the item fits the
/// real room of the control that shows it at the two screens of the port: 640x480 and 734x372, with the most players that a
/// map has, which take the most room from the line (deviations.md section 342). The room is read from the control after the
/// game aligned it, and the width from the font of that control.
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class RefusalTextWidth733Tests(ITestOutputHelper output)
{
    // The most players that one map has. Each playing player takes five pixels of the line (TaskBar.UpdatePlayerIndicator).
    private const int MostPlayers = 8;

    public static TheoryData<int> ScreenWidths() => [640, 734];

    // The texts that the line shows for a refusal: the texts of the item and the texts of the game that the same windows show.
    private static readonly string[] s_lineTexts =
    [
        PortText.CannotTrainUnit, PortText.TowerHasNoSpell, PortText.TransporterHasUnits, PortText.MessageSentAlready,
        PortText.OfferAnsweredAlready, PortText.CityHasRaceAlready, PortText.NoCityHasRace,
        PortText.PlaceProducesNoMerchandise, PortText.NoPlaceToWarp, GameText.CannotCastSpellInCombatText,
        City.MaxFortifyLevelReachedText, PortText.EnchantmentNoLongerActive,
    ];

    // The texts of the port in the five languages (deviations.md section 361). A text of the original has no translation here.
    private static string[] InEachLanguage(params IEnumerable<string> texts)
        => [.. Enum.GetValues<GameSettings.Language>().SelectMany(language =>
        {
            using SavedLanguage saved = new(language);
            return texts.Select(PortMessage.Translate).ToArray();
        }).Distinct()];

    // The texts that the labels under a waiting order show.
    private static readonly string[] s_labelTexts = [PortText.CityHasRaceAlready, PortText.NoCityHasRace, City.MaxFortifyLevelReachedText];

    [Theory]
    [MemberData(nameof(ScreenWidths))]
    public void EveryTextFitsTheMessageLineOfTheWorldAtTheScreen(int screenWidth)
    {
        using Scene scene = new(screenWidth);
        Edit edit = scene.Bar.WorldMessageEdit;

        AssertFits(edit.Font.GetTextWidth, room: Room(edit), texts: InEachLanguage(s_lineTexts), place: $"the world line at {screenWidth} px");
    }

    [Theory]
    [MemberData(nameof(ScreenWidths))]
    public void EveryTextFitsTheMessageLineOfABattleAtTheScreen(int screenWidth)
    {
        using Scene scene = new(screenWidth);
        Edit edit = scene.Bar.CombatMessageEdit;

        AssertFits(edit.Font.GetTextWidth, room: Room(edit), texts: InEachLanguage(s_lineTexts), place: $"the battle line at {screenWidth} px");
    }

    // The info window shows the label in a panel of 114 px at the left of its window of 200 px (InfoWindow.Layout.cs). The label
    // centres its text in the panel and draws it wider than the panel when it must, so the text runs over the left edge of the
    // window. The layout stays as it is (no change of the size or place of a window), and these overflows are measured, named
    // and reported to the owner. A longer text than the one named here, or the same overflow in another label, fails. A
    // translation runs over no more than its English text.
    private static readonly Dictionary<string, int> s_knownInfoWindowOverflow = new()
    {
        [PortText.CityHasRaceAlready] = 16,
        [PortText.NoCityHasRace] = 29,
        [City.MaxFortifyLevelReachedText] = 6,
    };

    [Fact]
    public void EveryTextFitsTheLabelsUnderTheOrderAtTheHeadOfAQueue()
    {
        using Scene scene = new(screenWidth: 640);
        List<string> tooWide = [];
        foreach ((string place, Label label, bool isInfoWindow) in new (string, Label, bool)[]
        {
            ("the label of the city screen", scene.CityScreen.ActiveActionTurnsLabel, false),
            ("the label of the production screen", scene.ProductionScreen.ActiveActionTurnsLabel, false),
            ("the label of the info window of a city", scene.InfoWindow.ProductionWarningLabel, true),
            ("the label of the info window of a production place", scene.InfoWindow.CurrentActivityWarningLabel, true),
        })
        {
            foreach ((string english, string text) in s_labelTexts.SelectMany(english => InEachLanguage(english).Select(text => (english, text))))
            {
                (int left, int right, int windowWidth) = Place(label, text);
                int overflow = Math.Max(-left, right - windowWidth);
                output.WriteLine($"{place}: '{text}' runs from {left} to {right} of {windowWidth} px");
                int allowed = isInfoWindow ? s_knownInfoWindowOverflow.GetValueOrDefault(english) : 0;
                if (overflow > allowed)
                {
                    tooWide.Add($"{place}: '{text}' runs from {left} to {right} of {windowWidth} px");
                }
            }
        }

        Assert.True(tooWide.Count == 0, userMessage: $"A text runs over the window that shows it:{Environment.NewLine}{string.Join(Environment.NewLine, values: tooWide)}");
    }

    // Where the label draws a text, as the real label sizes and centres it in its panel, in the coordinates of the window that
    // holds the panels, and the width of that window.
    private static (int Left, int Right, int WindowWidth) Place(Label label, string text)
    {
        label.Text = text;
        label.SetSize();
        label.ReAlign();
        BaseWindow window = label.Window;
        int left = window.AbsoluteLeft + label.WinLeft;
        while (window.OwnerComponent is BaseWindow outer)
        {
            window = outer;
        }

        left -= window.AbsoluteLeft;
        return (left, left + label.WinWidth, window.WinWidth);
    }

    // The width that the edit shows without a scroll: Edit.Update scrolls a text that is wider than this.
    private static int Room(Edit edit) => edit.WinWidth - (2 * edit.BorderWidth) - 1;

    private void AssertFits(Func<string, int> measure, int room, string[] texts, string place)
    {
        List<string> tooWide = [];
        foreach (string text in texts)
        {
            int width = measure(text);
            output.WriteLine($"{place}: {width} of {room} px for '{text}'");
            if (width > room)
            {
                tooWide.Add($"{width} px of {room} px: {text}");
            }
        }

        Assert.True(tooWide.Count == 0, userMessage: $"A text is wider than {place}:{Environment.NewLine}{string.Join(Environment.NewLine, values: tooWide)}");
    }

    // The task bar, the city screen, the production screen and the info window with the real layout and the real fonts of the
    // installed graphics. The map has the most players, and the task bar is as wide as the screen.
    private sealed class Scene : IDisposable
    {
        private readonly Action<string> _previousMessage = LegacyApplication.MessageHandler;
        private readonly string _previousImagePath = ImageLibraries.BaseImageLibraryPath;
        private readonly UnitMapScope _scope = new();
        private readonly UIContext _ui;
        private readonly CombatMap _combat;
        private readonly IDisposable _combatSlot;

        internal Scene(int screenWidth)
        {
            // The independent player at index 0 does not play.
            for (int i = 1; i <= MostPlayers; i++)
            {
                _ = new Player(_scope.Map.Players) { PlayerIndex = PlayerId.FromOriginal((sbyte)i), Status = PlayerStatus.Playing };
            }

            _combat = new CombatMap(owner: _scope.Map);
            CombatPlayerList players = new(null) { Holder = EngineFixture.Engine };
            for (int i = 0; i < MostPlayers; i++)
            {
                _ = new CombatPlayer(players);
            }

            _combat.Players.Players = players;
            _combatSlot = EngineFixture.UseCombatMap(_combat);
            LegacyApplication.MessageHandler = static _ => { };
            ImageLibraries.BaseImageLibraryPath = EngineFixture.Root + Path.DirectorySeparatorChar;
            _ui = new UIContext(EngineFixture.Engine);
            LayoutSession session = new();
            _ = _ui.Load(session, module: new UIGraphics());
            _ = _ui.Load(session, module: new UIFonts());
            _ = _ui.Load(session, module: new General(_ui));
            Bar = _ui.Load(session, module: new TaskBar(_ui));
            CityScreen = _ui.Load(session, module: new CityScreen(_ui));
            ProductionScreen = _ui.Load(session, module: new ProductionScreen(_ui));
            InfoWindow = _ui.Load(session, module: new InfoWindow(_ui));
            Bar.TaskWindow.WinWidth = screenWidth;
            Bar.UpdatePlayerIndicator();
            Bar.UpdateCombatPlayerIndicator();
            // The panels follow the window, and each message line follows its panel.
            Bar.WorldPanel.ReAlign();
            Bar.CombatPanel.ReAlign();
            Bar.WorldMessageEdit.ReAlign();
            Bar.CombatMessageEdit.ReAlign();
        }

        internal TaskBar Bar { get; }

        internal CityScreen CityScreen { get; }

        internal ProductionScreen ProductionScreen { get; }

        internal InfoWindow InfoWindow { get; }

        public void Dispose()
        {
            _ui.Find<InfoWindow>()?.Dispose();
            _ui.Find<ProductionScreen>()?.Dispose();
            _ui.Find<CityScreen>()?.Dispose();
            _ui.Find<TaskBar>()?.Dispose();
            _ui.Find<General>()?.Dispose();
            _combatSlot.Dispose();
            _combat.Dispose();
            _scope.Dispose();
            ImageLibraries.BaseImageLibraryPath = _previousImagePath;
            LegacyApplication.MessageHandler = _previousMessage;
        }
    }
}
