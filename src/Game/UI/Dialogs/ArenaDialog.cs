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
            Rect rectangle = new(x + UnitSlot.OpeningLeft, y + UnitSlot.OpeningTop, x + UnitSlot.OpeningRight, y + UnitSlot.OpeningBottom);
            if (!lockedSurface.TryNarrowClip(rectangle))
            {
                return;
            }

            Units.Alignment alignment = unit.GetAlignment();
            LibraryImage? image;
            if ((byte)alignment < UI.Graphics.UnitBackgrounds.Count)
            {
                image = ImageDraw.Required(UI.Graphics.UnitBackgrounds, index: (int)alignment);
                image.ShowClipped(x + UnitSlot.CenterX - (image.Width / 2), y + UnitSlot.CenterY - (image.Height / 2), lockedSurface);
            }

            info = default;
            info.Direction = UnitHexSprite.DefaultDirection;
            info.Overlays = UnitOverlayModes.HitPoints | UnitOverlayModes.Rank;
            _ = unit.Show(x - UnitSlot.UnitShiftX, y - UnitSlot.UnitShiftY, lockedSurface, info);
            if (!Event.TrainableUnits.Contains(unit))
            {
                image = ImageDraw.Required(UI.Graphics.UnitBackgrounds, index: UIGraphics.InactiveUnitBackground);
                image.ShowClipped(x + UnitSlot.CenterX - (image.Width / 2), y + UnitSlot.CenterY - (image.Height / 2), lockedSurface);
            }

            lockedSurface.ClipRectangle = saveRectangle;
            if (Event.TrainableUnits.Contains(unit) && Event.Arena.UnitTrainCost(unit) is { } unitTrainCost)
            {
                UI.Fonts.Age8.Color = Color.Black;
                UI.Fonts.Age8.SetTextCentered(x + UnitSlot.CenterX, y + 62, text: unitTrainCost.ToString(CultureInfo.InvariantCulture), lockedSurface);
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
        UI.General.PlayButtonSound(ButtonSound.Click);
        Window.Visible = false;
    }

    // AoWArenaDlg.pas:158
    public void SelectBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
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
        if (Event[slot] is { } troop)
        {
            Event.SelectedUnits = sender.Checked ? Event.SelectedUnits.Including(troop) : Event.SelectedUnits.Except(troop);
            if (Event.TrainableUnits.Contains(troop))
            {
                if (sender.Checked)
                {
                    UI.General.PlayButtonSound(ButtonSound.Check);
                }
                else
                {
                    UI.General.PlayButtonSound(ButtonSound.Uncheck);
                }
            }
        }

        CheckBox[] checks = [Unit1CheckBox, Unit2CheckBox, Unit3CheckBox, Unit4CheckBox, Unit5CheckBox, Unit6CheckBox, Unit7CheckBox, Unit8CheckBox];
        for (int i = 0; i < checks.Length; i++)
        {
            checks[i].Checked = Event[i] is { } listed && Event.SelectedUnits.Contains(listed);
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
        x = x + (HexGeometry.ColumnPixels / 2) - (viewWidth >>> 1);
        y = y + (HexGeometry.RowPixels / 2) - (viewHeight >>> 1);
        if (x < MapPicture.HiddenEdge)
        {
            x = MapPicture.HiddenEdge;
        }

        if (y < MapPicture.HiddenEdge)
        {
            y = MapPicture.HiddenEdge;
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
    public void DlgKeyDown(in VirtualKey key, ShiftStates shift)
    {
        if (key == VirtualKey.Escape)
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
        dialog.UI.General.Manager.OverlayPriority = WindowManager.ModalOverlayPriority;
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
