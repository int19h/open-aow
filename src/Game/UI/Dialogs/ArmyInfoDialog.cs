// Translated from AoWArmyInfoDlg.pas.
using System.Diagnostics.CodeAnalysis;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;

using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Game.Units;

using Aow.Rtl;

namespace Aow.Game.UI.Dialogs;

// unit-info window open. completion callback. army-info event
public sealed partial class ArmyInfoDialog(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Panel UnitPanel { get; private set; } = null!;
    public Label TitleLabel { get; private set; } = null!;
    public Window Window { get; private set; } = null!;
    public Memo MessageMemo { get; private set; } = null!;
    public Image FaceFrame { get; private set; } = null!;
    public Label HeaderLabel { get; private set; } = null!;

    private bool _unitInfoShown;
    private ExecuteDoneEvent? _close;

    // The log that the open window shows. ShowArmyInfo sets it and the hide clears it.
    [AllowNull]
    private ArmyInfoEventLog Event { get; set; }

    private ArmyInfoEventLog? EventOrNull => Event;

    // AoWArmyInfoDlg.pas:63
    public void DrawUnit(int index, in Rect unitRectangle, ref LockedSurface lockedSurface)
    {
        if (EventOrNull is null)
        {
            return;
        }

        UnitShowInfo info;
        if (index < Event.ArmyView.Units.Count)
        {
            Rect oldClip = lockedSurface.ClipRectangle;
            if (!lockedSurface.TryNarrowClip(unitRectangle))
            {
                return;
            }

            int x = (unitRectangle.Right + unitRectangle.Left) / 2;
            int y = (unitRectangle.Top + unitRectangle.Bottom) / 2;
            Units.Alignment alignment = Event.ArmyView.Units[index].GetAlignment();
            LibraryImage? image;
            if ((int)alignment < UI.Graphics.UnitBackgrounds.Count)
            {
                // { D3 masks the enum index after the original full-byte guard. }
                image = ImageDraw.Required(UI.Graphics.UnitBackgrounds, index: (int)alignment);
                image.ShowClipped(x - (image.Width / 2), y - (image.Height / 2), lockedSurface);
            }

            info = default;
            info.Direction = UnitHexSprite.DefaultDirection;
            info.Overlays = UnitOverlayModes.HitPoints | UnitOverlayModes.Rank;
            _ = Event.ArmyView.Units[index].Show(x - UnitSlot.UnitCenterX, y - UnitSlot.UnitCenterY, lockedSurface, info);
            if (!Event.SelectedUnits.Contains(Event.ArmyView.Units[index]))
            {
                image = ImageDraw.Required(UI.Graphics.UnitBackgrounds, index: UIGraphics.InactiveUnitBackground);
                image.ShowClipped(x - (image.Width / 2), y - (image.Height / 2), lockedSurface);
            }

            lockedSurface.ClipRectangle = oldClip;
        }
    }

    // AoWArmyInfoDlg.pas:92
    public void ClearEvent()
    {
        if (_unitInfoShown)
        {
            _unitInfoShown = false;
            UI.UnitWindow.MainWindow.Priority = UI.ControlWindow.MainWindow.Priority;
            UI.UnitWindow.MainWindow.Visible = false;
        }

        ExecuteDoneEvent? notify = _close;
        ArmyInfoEventLog? eventLog = EventOrNull;
        _close = null;
        Event = null;
        // The Show method sets the callback and the log together.
        notify?.Invoke(eventLog!);
    }

    // AoWArmyInfoDlg.pas:109
    public void CloseBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        Window.Visible = false;
    }

    // AoWArmyInfoDlg.pas:115
    public void CloseClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        Window.Visible = false;
    }

    // AoWArmyInfoDlg.pas:121
    public void U1MouseDown(MouseButton button, ShiftStates shift, int x, int y, int slot)
    {
        int count = Event.ArmyView.Units.Count;
        if (slot < count)
        {
            Troop? troop = Event.ArmyView.Units.GetUnitOrNull(slot);
            UI.General.SelectedUnit = troop;
            if (button == MouseButton.Left)
            {
                _unitInfoShown = true;
                UI.UnitWindow.ShowUnit();
                UI.UnitWindow.MainWindow.Priority = Window.Priority + 1;
            }
        }
    }

    // AoWArmyInfoDlg.pas:134
    public void U1PreDraw(Frame sender, LockedSurface lockedSurface, int slot)
    {
        Rect unitRectangle = default;
        unitRectangle.Left = sender.WinLeft + UnitPanel.AbsoluteLeft + 1;
        unitRectangle.Right = sender.WinWidth + unitRectangle.Left;
        unitRectangle.Top = sender.WinTop + UnitPanel.AbsoluteTop;
        unitRectangle.Bottom = sender.WinHeight + unitRectangle.Top;
        DrawUnit(slot, unitRectangle, ref lockedSurface);
    }

    // AoWArmyInfoDlg.pas:146
    public void FaceFramePreDraw(LockedSurface lockedSurface)
    {
        if (EventOrNull is null)
        {
            return;
        }

        Rect faceRectangle = default;
        faceRectangle.Left = FaceFrame.WinLeft + Window.WinLeft;
        faceRectangle.Right = FaceFrame.WinWidth + faceRectangle.Left;
        faceRectangle.Top = FaceFrame.WinTop + Window.WinTop;
        faceRectangle.Bottom = FaceFrame.WinHeight + faceRectangle.Top;

        Event.SelectedUnits.FirstOrDefault()?.ShowFace(faceRectangle, lockedSurface);
    }

    // AoWArmyInfoDlg.pas:161
    public void DlgHide() => ClearEvent();

    // AoWArmyInfoDlg.pas:166
    public void DlgKeyDown(in VirtualKey key, ShiftStates shift)
    {
        if (key.DismissesReport)
        {
            Window.Visible = false;
        }
    }

    internal static void ShowArmyInfo(ArmyInfoDialog dialog, ArmyInfoEventLog eventLog, ExecuteDoneEvent? done)
    {
        EventWindows.CloseForNextLog(dialog.Window, holdsLog: () => dialog.EventOrNull is not null, finish: dialog.ClearEvent);
        dialog._close = done;
        dialog.Event = eventLog;
        string text = eventLog.Messages.Text;
        dialog.MessageMemo.Items.Text = text;
        dialog.TitleLabel.Text = eventLog.Title;
        dialog.HeaderLabel.Text = eventLog.Description;
        dialog.Window.Visible = true;
        dialog._unitInfoShown = false;
    }
}
