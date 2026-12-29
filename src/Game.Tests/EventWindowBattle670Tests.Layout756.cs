using System.Text;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Platform;
using Aow.Rtl;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 756. The way to the background saves the window layout during a battle too. A battle moves
/// the map window to its battle place, and the saved place of the world map stays the one before the battle.
/// </summary>
public sealed partial class EventWindowBattle670Tests
{
    private const int WorldPlace = 9;
    private const int BattlePlace = 11;

    [InstalledCreateFact]
    public Task TheLayoutSavedDuringABattleKeepsThePlaceOfTheWorldMap() => RunAlone(PlayLayout);

    private static void PlayLayout(MainForm form, StringBuilder report)
    {
        MapWindow mapWindow = form.UI.MapWindow;
        GameSettings settings = form.UI.Engine.Registry;
        Rect world = new(40, 30, 420, 330);
        Rect battle = new(10, 20, 500, 360);
        mapWindow.MainWindow.Alignment.AlignWidth = AlignWidth.Left;
        mapWindow.MainWindow.Alignment.AlignHeight = AlignHeight.Top;
        mapWindow.MainWindow.Alignment.LeftOffset = world.Left;
        mapWindow.MainWindow.Alignment.TopOffset = world.Top;
        mapWindow.MainWindow.WinWidth = world.Right;
        mapWindow.MainWindow.WinHeight = world.Bottom;
        mapWindow.MapAlignWidth = AlignWidth.Left;
        mapWindow.MapAlignHeight = AlignHeight.Top;
        mapWindow.MapRectangle = battle;
        AssertSaved();

        StartBattle(form, report: report);
        Assert.Equal(battle.Left, mapWindow.MainWindow.Alignment.LeftOffset);
        AssertSaved();

        // The player moves the window during the battle. That is the battle place from now on.
        battle.Left = 15;
        mapWindow.MainWindow.Alignment.LeftOffset = battle.Left;
        AssertSaved();

        EndBattle(form, report: report);
        Assert.Equal(world.Left, mapWindow.MainWindow.Alignment.LeftOffset);
        AssertSaved();

        void AssertSaved()
        {
            form.UI.General.SaveLayout();
            Assert.Equal(world, settings.ReadRectangle(WorldPlace));
            Assert.Equal(battle, settings.ReadRectangle(BattlePlace));
        }
    }
}
