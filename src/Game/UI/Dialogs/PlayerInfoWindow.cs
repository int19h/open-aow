// Translated from AoWPInfoWin.pas.
using System.Globalization;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Graphics;
using Aow.Rtl;
using static Aow.Rtl.IntegerObjects;

namespace Aow.Game.UI.Dialogs;

public sealed partial class PlayerInfoWindow(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Window MainWindow { get; private set; } = null!;
    public ListBox EventList { get; private set; } = null!;
    public Label OfTheLabel { get; private set; } = null!;
    public Label TurnLabel { get; private set; } = null!;
    public Image RaceShield { get; private set; } = null!;
    public Panel FaceFrame { get; private set; } = null!;
    public Label PlayerLabel { get; private set; } = null!;
    public Label RaceLabel { get; private set; } = null!;

    // AoWPInfoWin.pas:173
    public void UpdatePlayer()
    {
        StrategicMap strategicMap = UI.Engine.StrategicMap;
        if (PlayerIdExtensions.ToOriginal(strategicMap.SeatedPlayer) > -1)
        {
            string name = strategicMap.Players[strategicMap.SeatedPlayer].GetName();
            UI.PlayerInfoWindow.PlayerLabel.Text = name;
            StrategicMap engineStrategicMap = UI.Engine.StrategicMap;
            if (engineStrategicMap.SeatedPlayer != PlayerId.Independent)
            {
                Player? player = engineStrategicMap.Players[engineStrategicMap.SeatedPlayer];
                string raceNamesPlural = UI.Engine.TranslateResourceString(GameTables.RaceNamesPluralTexts[player.RequiredRace]);
                UI.PlayerInfoWindow.RaceLabel.Text = raceNamesPlural;
            }

            string day = UI.Engine.TranslateResourceString(GameText.DayText);
            StrategicMap toStringStrategicMap = UI.Engine.StrategicMap;
            UI.PlayerInfoWindow.TurnLabel.Text = $"{day} {toStringStrategicMap.Day.ToString(CultureInfo.InvariantCulture)}";
            int raceIndex = toStringStrategicMap.Players[toStringStrategicMap.SeatedPlayer].PlayerRace ?? RaceNumber.Independents;

            UI.PlayerInfoWindow.RaceShield.CurrentImage = raceIndex + UIGraphics.RaceShieldPictureBase;
            // The original shows a panel that the player closed again when the seated player changes (deviations.md section 365).
            UI.PlayerInfoWindow.MainWindow.Visible = !UI.General.IsClosedByPlayer(UI.PlayerInfoWindow.MainWindow);
        }
    }

    // AoWPInfoWin.pas:190
    public void UpdateEvents()
    {
        EventList.Items.Clear();
        StrategicMap strategicMap = UI.Engine.StrategicMap;
        if (PlayerIdExtensions.ToOriginal(strategicMap.SeatedPlayer) > -1)
        {
            strategicMap.Players[strategicMap.SeatedPlayer].EventLogbook.ListEvents(EventList.Items);
        }

        int count = EventList.Items.Count;
        EventList.ListOffset = count - 1;
    }

    // AoWPInfoWin.pas:67
    public void MinClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        MainWindow.Visible = false;
        UI.General.NoteClosedByPlayer(MainWindow, isClosed: true);
    }

    // AoWPInfoWin.pas:72
    public void EventListDoubleClick()
    {
        object? objectValue = EventList.Items.Objects[EventList.Selected];
        StrategicMap strategicMap = UI.Engine.StrategicMap;
        _ = strategicMap.Players[strategicMap.SeatedPlayer].EventLogbook[ObjectToInt(objectValue)].Execute(true, trigger: ExecuteTrigger.User, done: null);
    }

    // AoWPInfoWin.pas:78
    public void EventListPreDrawItem(in Rect drawRectangle, int drawItem, ref readonly LockedSurface lockedSurface)
    {
        if (drawItem != EventList.Selected)
        {
            object? objectValue = EventList.Items.Objects[drawItem];
            StrategicMap strategicMap = UI.Engine.StrategicMap;
            Color textColor = strategicMap.Players[strategicMap.SeatedPlayer].EventLogbook[ObjectToInt(objectValue)].TextColor;
            EventList.TextColor = textColor;
        }
    }

    // AoWPInfoWin.pas:85
    public void EventListDrawItem(in Rect drawRectangle, int drawItem, ref readonly LockedSurface lockedSurface)
    {
        object? objectValue = EventList.Items.Objects[drawItem];
        StrategicMap strategicMap = UI.Engine.StrategicMap;
        int? leftIcon = strategicMap.Players[strategicMap.SeatedPlayer].EventLogbook[ObjectToInt(objectValue)].LeftIcon;
        StrategicMap engineStrategicMap = UI.Engine.StrategicMap;
        int? middleIcon = engineStrategicMap.Players[engineStrategicMap.SeatedPlayer].EventLogbook[ObjectToInt(objectValue)].MiddleIcon;
        StrategicMap getPlayersStrategicMap = UI.Engine.StrategicMap;
        int? rightIcon = getPlayersStrategicMap.Players[getPlayersStrategicMap.SeatedPlayer].EventLogbook[ObjectToInt(objectValue)].RightIcon;
        // The icons of an event have 36 columns, and each of the three starts 12 columns after the one before it. A left icon
        // without a middle one stands in the center of the columns.
        if (leftIcon is >= 0 and int left)
        {
            if (middleIcon is null)
            {
                LibraryImage eventIcon = ImageDraw.Required(UI.Graphics.EventIcons, index: left);
                eventIcon.ShowClipped(drawRectangle.Left + ((36 - eventIcon.Width) / 2), drawRectangle.Top + 1, lockedSurface);
            }
            else
            {
                ImageDraw.Required(UI.Graphics.EventIcons, index: left).ShowClipped(drawRectangle.Left, drawRectangle.Top + 1, lockedSurface);
            }
        }

        if (middleIcon is >= 0 and int middle)
        {
            ImageDraw.Required(UI.Graphics.EventIcons, index: middle).ShowClipped(drawRectangle.Left + 12, drawRectangle.Top + 1, lockedSurface);
        }

        if (rightIcon is >= 0 and int right)
        {
            ImageDraw.Required(UI.Graphics.EventIcons, index: right).ShowClipped(drawRectangle.Left + 24, drawRectangle.Top + 1, lockedSurface);
        }
    }

    // AoWPInfoWin.pas:100
    public void PInfoWinResize()
    {
        MainWindow.Alignment.RightOffset = MainWindow.WindowManager.WinWidth - MainWindow.WinLeft - MainWindow.WinWidth;
        MainWindow.Alignment.BottomOffset = UI.General.Manager.WinHeight - MainWindow.WinTop - MainWindow.WinHeight;
    }

    // AoWPInfoWin.pas:109
    public void EventListMouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        if (EventList.Selected > -1 && button == MouseButton.Right)
        {
            object? objectValue = EventList.Items.Objects[EventList.Selected];
            StrategicMap strategicMap = UI.Engine.StrategicMap;
            strategicMap.Players[strategicMap.SeatedPlayer].EventLogbook[ObjectToInt(objectValue)].ViewLocation();
        }
    }

    // AoWPInfoWin.pas:116
    public void CenterButtonClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        StrategicMap strategicMap = UI.Engine.StrategicMap;
        if (strategicMap.Players[strategicMap.SeatedPlayer].Leader is not null)
        {
            (int x, int y, int mapLevel) = strategicMap.Players[strategicMap.SeatedPlayer].LeaderLocation;
            if (x > -1)
            {
                strategicMap.CenterViewTo(x, y, mapLevel);
                UI.Engine.StrategicMap.PlayCenterAnimation(x, y, mapLevel: mapLevel);
            }
        }
    }

    // AoWPInfoWin.pas:137
    public void FaceFrDraw(LockedSurface lockedSurface)
    {
        StrategicMap strategicMap = UI.Engine.StrategicMap;
        if (PlayerIdExtensions.ToOriginal(strategicMap.SeatedPlayer) > -1)
        {
            Rect faceRectangle = new(FaceFrame.AbsoluteLeft + 3, FaceFrame.AbsoluteTop + 3, FaceFrame.AbsoluteLeft + FaceFrame.WinWidth - 3, FaceFrame.AbsoluteTop + FaceFrame.WinHeight - 3);
            strategicMap.Players[strategicMap.SeatedPlayer].GetFace()?.ShowStretched(faceRectangle, lockedSurface);
        }
    }

    // AoWPInfoWin.pas:149
    public void FaceFrMouseDown(MouseButton button, ShiftStates shift, int mouseX, int mouseY)
    {
        StrategicMap strategicMap = UI.Engine.StrategicMap;
        if (strategicMap.Players[strategicMap.SeatedPlayer].Leader is not null)
        {
            if (strategicMap.Players[strategicMap.SeatedPlayer].LeaderLocation.X >= 0)
            {
                Player? player = strategicMap.Players[strategicMap.SeatedPlayer];
                UI.General.SelectedUnit = player.Leader;
                switch (button)
                {
                    case MouseButton.Left:
                        UI.UnitWindow.ShowUnit();
                        break;
                    case MouseButton.Right:
                        CenterButtonClick();
                        break;
                    case MouseButton.Middle:
                    default:
                        break;
                }
            }
        }
    }

    // AoWPInfoWin.pas:167
    public void HelpClick() => UI.HelpWindow.ShowHelp(502);
}
