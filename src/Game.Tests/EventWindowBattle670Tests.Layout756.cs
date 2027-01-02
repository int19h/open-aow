using System.Text;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Platform;

using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 756. The way to the background saves the window layout during a battle too. A battle moves
/// the map window to its battle place, and the saved place of the world map stays the one before the
/// battle. A battle that the player does not see stretches the chat window, and the saved height
/// stays the one before the battle. Each test saves before, during and after a battle.
/// </summary>
public sealed class EventWindowLayout756Tests(ITestOutputHelper output) : EventWindowBattleTestBase(output)
{
    private const int ChatPlace = (int)WindowLayoutSlot.Chat;
    private const int WorldPlace = (int)WindowLayoutSlot.WorldMap;
    private const int BattlePlace = (int)WindowLayoutSlot.BattleMap;

    private static readonly Rect s_worldPlace = new(40, 30, 420, 330);
    private static readonly Rect s_battlePlace = new(10, 20, 500, 360);

    [InstalledCreateFact]
    public Task TheLayoutSavedDuringABattleKeepsThePlaceOfTheWorldMap()
        => RunAlone(static (form, report) => PlayLayout(form, report, world: s_worldPlace, battle: s_battlePlace));

    [InstalledCreateFact]
    public Task AMapWindowThatFillsItsSpaceIsSavedAsNoPlace()
        => RunAlone(static (form, report) => PlayLayout(form, report, world: null, battle: null));

    [InstalledCreateFact]
    public Task ABattlePlaceDoesNotBecomeThePlaceOfAWorldMapThatFillsItsSpace()
        => RunAlone(static (form, report) => PlayLayout(form, report, world: null, battle: s_battlePlace));

    [InstalledCreateFact]
    public Task TheLayoutSavedDuringABattleWithoutSoundsKeepsTheHeightOfTheChatWindow() => RunAlone(PlaySilentBattle);

    // No place is a window that fills its space, which is AlignWidth.Both and a saved rectangle of zeros.
    private static void PlayLayout(MainForm form, StringBuilder report, Rect? world, Rect? battle)
    {
        MapWindow mapWindow = form.UI.MapWindow;
        GameSettings settings = form.UI.Engine.Registry;
        if (world is { } worldPlace)
        {
            mapWindow.MainWindow.Alignment.AlignWidth = AlignWidth.Left;
            mapWindow.MainWindow.Alignment.AlignHeight = AlignHeight.Top;
            mapWindow.MainWindow.Alignment.LeftOffset = worldPlace.Left;
            mapWindow.MainWindow.Alignment.TopOffset = worldPlace.Top;
            mapWindow.MainWindow.WinWidth = worldPlace.Right;
            mapWindow.MainWindow.WinHeight = worldPlace.Bottom;
        }

        if (battle is { } battlePlace)
        {
            mapWindow.MapAlignWidth = AlignWidth.Left;
            mapWindow.MapAlignHeight = AlignHeight.Top;
            mapWindow.MapRectangle = battlePlace;
        }

        AlignWidth worldAlignWidth = world is null ? AlignWidth.Both : AlignWidth.Left;
        AlignWidth battleAlignWidth = battle is null ? AlignWidth.Both : AlignWidth.Left;
        Assert.Equal(worldAlignWidth, mapWindow.MainWindow.Alignment.AlignWidth);
        AssertSaved();

        StartBattle(form, report: report);
        Assert.Equal(battleAlignWidth, mapWindow.MainWindow.Alignment.AlignWidth);
        AssertSaved();

        if (battle is { } beforeTheMove)
        {
            // The player moves the window during the battle. That is the battle place from now on.
            battle = beforeTheMove with { Left = beforeTheMove.Left + 5 };
            mapWindow.MainWindow.Alignment.LeftOffset += 5;
            AssertSaved();
        }

        EndBattle(form, report: report);
        Assert.Equal(worldAlignWidth, mapWindow.MainWindow.Alignment.AlignWidth);
        AssertSaved();

        void AssertSaved()
        {
            // Other values are in the settings first, so a write that is left out shows.
            settings.WriteRectangle(WorldPlace, rectangle: new Rect(1, 2, 3, 4));
            settings.WriteRectangle(BattlePlace, rectangle: new Rect(5, 6, 7, 8));
            form.UI.General.SaveLayout();
            Assert.Equal(world ?? default, settings.ReadRectangle(WorldPlace));
            Assert.Equal(battle ?? default, settings.ReadRectangle(BattlePlace));
        }
    }

    private static void PlaySilentBattle(MainForm form, StringBuilder report)
    {
        // The window has a minimum size, and a battle that shows it enlarges a smaller one.
        const int chatWidth = 500, chatHeight = 200;
        Window chat = form.UI.ChatWindow.MainWindow;
        Assert.True(chatWidth > chat.MinWidth && chatHeight > chat.MinHeight);
        CombatMapEvents events = form.UI.CombatMapEvents;
        GameSettings settings = form.UI.Engine.Registry;
        chat.WinLeft = 20;
        chat.WinWidth = chatWidth;
        chat.WinHeight = chatHeight;

        // The window tells in this way that the player moved it.
        chat.RaiseChange();
        chat.RaisePlacedByPlayer();
        AssertSaved();

        // The game turns the sounds off for a battle that the player does not see. The battle window
        // steps run again here for the same battle without sounds.
        StartBattle(form, report: report);
        StrategicMap map = form.UI.Engine.StrategicMap;
        events.CombatMapDeactivateMap();
        map.CombatMap!.PlaySounds = false;
        events.CombatMapActivateMap();
        Run(form, count: 5);
        _ = report.AppendLine($"chat height {chatHeight}, during the battle {chat.WinHeight}");
        Assert.NotEqual(chatHeight, chat.WinHeight);
        AssertSaved();

        EndBattle(form, report: report);
        Assert.Equal(chatHeight, chat.WinHeight);
        AssertSaved();

        // The height of a battle that is over answers no more.
        chat.WinHeight = chatHeight + 20;
        Assert.Equal(chatHeight + 20, events.ChatHeightBeforeBattle);

        void AssertSaved()
        {
            settings.WriteRectangle(ChatPlace, rectangle: new Rect(1, 2, 3, 4));
            form.UI.General.SaveLayout();
            Assert.Equal(new Rect(20, chat.Alignment.BottomOffset, chatWidth, chatHeight), settings.ReadRectangle(ChatPlace));
        }
    }
}
