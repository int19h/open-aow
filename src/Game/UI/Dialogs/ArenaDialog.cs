// Translated from AoWArenaDlg.pas.
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.Events;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Graphics;
using Aow.Rtl;
using static Aow.Rtl.DelphiAssert;

namespace Aow.Game.UI.Dialogs;

// arena event. completion callback
public sealed partial class ArenaDialog(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Window Window { get; private set; } = null!;
    public Panel UnitPanel { get; private set; } = null!;
    public CheckBox Unit1CheckBox { get; private set; } = null!;
    public CheckBox Unit2CheckBox { get; private set; } = null!;
    public CheckBox Unit3CheckBox { get; private set; } = null!;
    public CheckBox Unit4CheckBox { get; private set; } = null!;
    public CheckBox Unit5CheckBox { get; private set; } = null!;
    public CheckBox Unit6CheckBox { get; private set; } = null!;
    public CheckBox Unit7CheckBox { get; private set; } = null!;
    public CheckBox Unit8CheckBox { get; private set; } = null!;
    public Label SelectionInfoLabel { get; private set; } = null!;
    public UserDrawBox MapView { get; private set; } = null!;

    // The log that the open window shows. ShowArena sets it and the hide clears it.
    [AllowNull]
    private EnterArenaEventLog Event { get; set; }

    private EnterArenaEventLog? EventOrNull => Event;

    private ExecuteDoneEvent? _close;

    // AoWArenaDlg.pas:104
    public void DrawUnit(int index, int x, int y, ref LockedSurface lockedSurface)
    {
        UnitShowInfo info;
        // A unit that left the game while the window is open has nothing to show.
        if (index < Event.Count && Event[index] is { } unit)
        {
            Rect saveRectangle = lockedSurface.ClipRectangle;
            Rect rectangle = new(x + 5, y + 4, x + 46, y + 56);
            if (!lockedSurface.TryNarrowClip(rectangle))
            {
                return;
            }

            Units.Alignment alignment = unit.GetAlignment();
            LibraryImage? image;
            if ((byte)alignment < UI.Graphics.UnitBackgrounds.Count)
            {
                image = ImageDraw.Required(UI.Graphics.UnitBackgrounds, index: (int)alignment);
                image.ShowClipped(x + 25 - (image.Width / 2), y + 30 - (image.Height / 2), lockedSurface);
            }

            info = default;
            info.Direction = 3;
            info.Overlays = UnitOverlayModes.HitPoints | UnitOverlayModes.Rank;
            _ = unit.Show(x - 8, y - 5, lockedSurface, info);
            if (!Event.TrainableUnits.Contains(unit))
            {
                image = ImageDraw.Required(UI.Graphics.UnitBackgrounds, index: 7);
                image.ShowClipped(x + 25 - (image.Width / 2), y + 30 - (image.Height / 2), lockedSurface);
            }

            lockedSurface.ClipRectangle = saveRectangle;
            if (Event.TrainableUnits.Contains(unit) && Event.Arena.UnitTrainCost(unit) is { } unitTrainCost)
            {
                UI.Fonts.Age8.Color = Color.Black;
                UI.Fonts.Age8.SetTextCentered(x + 25, y + 62, text: unitTrainCost.ToString(CultureInfo.InvariantCulture), lockedSurface);
            }
        }
    }

    // AoWArenaDlg.pas:140
    public void ClearEvent()
    {
        UI.General.Manager.OverlayPriority = 0;
        ExecuteDoneEvent? notify = _close;
        EnterArenaEventLog? eventValue = EventOrNull;
        _close = null;
        Event = null;
        // The Show method sets the callback and the log together.
        notify?.Invoke(eventValue!);
    }

    // AoWArenaDlg.pas:152
    public void CloseClick()
    {
        UI.General.PlayButtonSound(0);
        Window.Visible = false;
    }

    // AoWArenaDlg.pas:158
    public void SelectBtnClick()
    {
        UI.General.PlayButtonSound(0);
        if (!Window.ValidateSubject())
        {
            return;
        }

        if (UI.Engine.StrategicMap.WarnUnlessAllowed(Event.Train()))
        {
            Window.Visible = false;
        }
    }

    // AoWArenaDlg.pas:170
    public void U1Change(CheckBox sender, int slot)
    {
        if (Event[slot] is not { } troop)
        {
            return;
        }

        Event.SelectedUnits = sender.Checked ? Event.SelectedUnits.Including(troop) : Event.SelectedUnits.Except(troop);

        Unit1CheckBox.Checked = Event[0] is { } first && Event.SelectedUnits.Contains(first);
        Unit2CheckBox.Checked = Event[1] is { } second && Event.SelectedUnits.Contains(second);
        Unit3CheckBox.Checked = Event[2] is { } third && Event.SelectedUnits.Contains(third);
        Unit4CheckBox.Checked = Event[3] is { } fourth && Event.SelectedUnits.Contains(fourth);
        Unit5CheckBox.Checked = Event[4] is { } fifth && Event.SelectedUnits.Contains(fifth);
        Unit6CheckBox.Checked = Event[5] is { } sixth && Event.SelectedUnits.Contains(sixth);
        Unit7CheckBox.Checked = Event[6] is { } seventh && Event.SelectedUnits.Contains(seventh);
        Unit8CheckBox.Checked = Event[7] is { } eighth && Event.SelectedUnits.Contains(eighth);
        if (Event.TrainableUnits.Contains(troop))
        {
            if (sender.Checked)
            {
                UI.General.PlayButtonSound(1);
            }
            else
            {
                UI.General.PlayButtonSound(2);
            }
        }

        if (!Event.SelectedUnits.IsEmpty)
        {
            SelectionInfoLabel.TextColor = Event.CanTrain().IsAllowed ? Color.Black : new Color(149, 0, 0);

            string selectionInfo = Event.GetSelectionInfo();
            SelectionInfoLabel.Text = selectionInfo;
        }
        else
        {
            SelectionInfoLabel.Text = "";
        }
    }

    // AoWArenaDlg.pas:196
    public void U1PreDraw(CheckBox sender, LockedSurface lockedSurface, int slot) => DrawUnit(slot, UnitPanel.AbsoluteLeft + sender.WinLeft, UnitPanel.AbsoluteTop + sender.WinTop, ref lockedSurface);

    // AoWArenaDlg.pas:201
    public void DlgHide() => ClearEvent();

    // AoWArenaDlg.pas:206
    public void MapViewDraw(UIComponent sender, LockedSurface lockedSurface)
    {
        Rect viewRectangle = new(Window.WinLeft + sender.WinLeft, Window.WinTop + sender.WinTop, Window.WinLeft + sender.WinLeft + sender.WinWidth, Window.WinTop + sender.WinTop + sender.WinHeight);
        int viewWidth = viewRectangle.Right - viewRectangle.Left;
        int viewHeight = viewRectangle.Bottom - viewRectangle.Top;
        int hexY = Event.Arena.HexY;
        (int x, int y) = HexGeometry.HexToPixel(Event.Arena.HexX, hexY);
        x = x + 16 - (viewWidth >>> 1);
        y = y + 16 - (viewHeight >>> 1);
        if (x < 16)
        {
            x = 16;
        }

        if (y < 16)
        {
            y = 16;
        }

        LockedSurface mapSurfaceDescription = LockedSurface.CreateFrom(lockedSurface, region: viewRectangle);
        int hexLevel = Event.Arena.HexLevel;
        _ = UI.Engine.StrategicMap.SetViewPort(x, y, mapLevel: hexLevel, viewRectangle.Right - viewRectangle.Left, viewRectangle.Bottom - viewRectangle.Top);
        UI.Engine.StrategicMap.UpdateStaticScene();
        UI.Engine.StrategicMap.UpdateDynamicScene();
        UI.Engine.StrategicMap.DrawStaticScene(in mapSurfaceDescription);
        UI.Engine.StrategicMap.DrawDynamicScene(mapSurfaceDescription);
    }

    // AoWArenaDlg.pas:224
    public void MapViewUpdate() => MapView.IsDrawn = MapView.IsDrawn && (UI.Engine.StrategicMap.Frame & 1) != 0;

    // AoWArenaDlg.pas:229
    public void DlgDrawBack()
    {
    }

    // AoWArenaDlg.pas:232
    public void DlgKeyDown(in int key, ShiftStates shift)
    {
        if (key == 27)
        {
            Window.Visible = false;
        }
    }

    internal static void ShowArena(ArenaDialog dialog, EnterArenaEventLog eventValue, ExecuteDoneEvent? done)
    {
        EventWindows.CloseForNextLog(dialog.Window, holdsLog: () => dialog.EventOrNull is not null, finish: dialog.ClearEvent);
        Assert(dialog.EventOrNull is null, message: "", file: "AoWArenaDlg.pas", line: 94);
        ResetArena(dialog);
        dialog._close = done;
        dialog.Event = eventValue;
        dialog.UI.General.Manager.OverlayPriority = 49;
        dialog.Window.HasSubject = () => dialog.EventOrNull is null || dialog.Event.HasUnitInPlay();
        dialog.Window.Visible = true;
    }

    internal static void ResetArena(ArenaDialog dialog)
    {
        dialog.Unit1CheckBox.Checked = false;
        dialog.Unit2CheckBox.Checked = false;
        dialog.Unit3CheckBox.Checked = false;
        dialog.Unit4CheckBox.Checked = false;
        dialog.Unit5CheckBox.Checked = false;
        dialog.Unit6CheckBox.Checked = false;
        dialog.Unit7CheckBox.Checked = false;
        dialog.Unit8CheckBox.Checked = false;
        dialog.SelectionInfoLabel.Text = "";
    }
}
