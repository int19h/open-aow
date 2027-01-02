// Translated from AoWPartyJoin.pas.
using System.Diagnostics.CodeAnalysis;
using Aow.Engine.Collections;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Game.Units;
using Aow.Game.World.Structures;
using Aow.Rtl;

namespace Aow.Game.UI.Dialogs;

// done callback, join event, details flag, selection mask, unit list, face unit
public sealed partial class PartyJoinDialog(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Panel UnitPanel { get; private set; } = null!;
    public Button MiddleButton { get; private set; } = null!;
    public Label TitleLabel { get; private set; } = null!;
    public Button RightButton { get; private set; } = null!;
    public Button LeftButton { get; private set; } = null!;
    public Window Window { get; private set; } = null!;
    public Memo JoinMemo { get; private set; } = null!;
    public Image FaceFrame { get; private set; } = null!;

    private ExecuteDoneEvent? _done;

    // The offer that the open window shows. The Show methods set it and the hide clears it.
    [AllowNull]
    private JoinEventLog JoinEvent { get; set; }

    private JoinEventLog? JoinEventOrNull => JoinEvent;

    private bool _detailsOpen;
    private TroopSelection _selection;
    // PartyJoinDialogCreate makes the list when the layout runs.
    private UnitUserList _units = null!;
    private Troop? _faceUnit;

    // AoWPartyJoin.pas:73
    public bool ValidateJoin()
    {
        bool isOfferValid = IsOfferValid();
        if (!isOfferValid)
        {
            Window.Visible = false;
        }

        return isOfferValid;
    }

    // The window is open only while it holds its offer.
    private bool IsOfferValid() => JoinEventOrNull is not null && JoinEvent.Validate() && JoinEvent.HasUnitInPlay();

    // AoWPartyJoin.pas:79
    public void FinishDialog()
    {
        _units.Clear();
        _selection = default;
        _faceUnit = null;
        if (_detailsOpen)
        {
            _detailsOpen = false;
            UI.UnitWindow.MainWindow.Priority = UI.ControlWindow.MainWindow.Priority;
            UI.UnitWindow.MainWindow.Visible = false;
        }

        ExecuteDoneEvent? done = _done;
        EventLog? eventLog = JoinEventOrNull;
        _done = null;
        JoinEvent = null;
        // The dialog stores the callback and its event together.
        done?.Invoke(eventLog!);
    }

    // AoWPartyJoin.pas:99
    public void DrawUnit(int index, in Rect unitRectangle, ref LockedSurface surface)
    {
        UnitShowInfo info;
        if (index < _units.Count)
        {
            Rect oldClip = surface.ClipRectangle;
            if (!surface.TryNarrowClip(unitRectangle))
            {
                return;
            }

            int x = (unitRectangle.Right + unitRectangle.Left) / 2;
            int y = (unitRectangle.Top + unitRectangle.Bottom) / 2;
            Units.Alignment alignment = _units[index].GetAlignment();
            if ((int)alignment < UI.Graphics.UnitBackgrounds.Count)
            {
                LibraryImage? image = ImageDraw.Required(UI.Graphics.UnitBackgrounds, index: (int)alignment);
                image.ShowClipped(x - (image.Width / 2), y - (image.Height / 2), lockedSurface: surface);
            }

            info = default;
            info.Direction = 3;
            info.Overlays = UnitOverlayModes.HitPoints | UnitOverlayModes.Rank;
            _ = _units[index].Show(x - UnitSlot.UnitCenterX, y - UnitSlot.UnitCenterY, lockedSurface: surface, info);
            if (!_selection.Contains(_units[index]))
            {
                LibraryImage? image = ImageDraw.Required(UI.Graphics.UnitBackgrounds, index: UIGraphics.InactiveUnitBackground);
                image.ShowClipped(x - (image.Width / 2), y - (image.Height / 2), lockedSurface: surface);
            }

            surface.ClipRectangle = oldClip;
        }
    }

    // AoWPartyJoin.pas:127
    public void PartyJoinDialogCreate() => _units = new UnitUserList(null) { Holder = UI.Engine };

    // AoWPartyJoin.pas:132
    public void PartyJoinDialogDestroy() => _units?.Dispose();

    // AoWPartyJoin.pas:137
    public void LeftBtnClick()
    {
        if (ValidateJoin())
        {
            UI.General.PlayButtonSound(ButtonSound.Click);
            // ValidateJoin read the offer.
            if (UI.Engine.StrategicMap.WarnUnlessAllowed(JoinEvent.Accept()))
            {
                Window.Visible = false;
            }
        }
    }

    // AoWPartyJoin.pas:149
    public void MiddleBtnClick()
    {
        if (ValidateJoin())
        {
            UI.General.PlayButtonSound(ButtonSound.Click);
            // ValidateJoin read the offer.
            if (UI.Engine.StrategicMap.WarnUnlessAllowed(JoinEvent.Reject()))
            {
                Window.Visible = false;
            }
        }
    }

    // AoWPartyJoin.pas:161
    public void RightBtnClick()
    {
        if (ValidateJoin())
        {
            UI.General.PlayButtonSound(ButtonSound.Click);
            Window.Visible = false;
        }
    }

    // AoWPartyJoin.pas:170
    public void CloseClick()
    {
        if (ValidateJoin())
        {
            UI.General.PlayButtonSound(ButtonSound.Click);
            Window.Visible = false;
        }
    }

    // AoWPartyJoin.pas:179
    public void FaceFramePreDraw(LockedSurface surface)
    {
        Rect faceRectangle = default;
        if (ValidateJoin())
        {
            faceRectangle.Left = FaceFrame.WinLeft + Window.WinLeft;
            faceRectangle.Right = FaceFrame.WinWidth + faceRectangle.Left;
            faceRectangle.Top = FaceFrame.WinTop + Window.WinTop;
            faceRectangle.Bottom = FaceFrame.WinHeight + faceRectangle.Top;
            _faceUnit?.GetFace()?.ShowStretched(faceRectangle, lockedSurface: surface);
        }
    }

    // AoWPartyJoin.pas:194
    public void U1PreDraw(Frame sender, LockedSurface surface, int slot)
    {
        Rect unitRectangle = default;
        if (ValidateJoin())
        {
            unitRectangle.Left = sender.WinLeft + UnitPanel.AbsoluteLeft + 1;
            unitRectangle.Right = sender.WinWidth + unitRectangle.Left;
            unitRectangle.Top = sender.WinTop + UnitPanel.AbsoluteTop;
            unitRectangle.Bottom = sender.WinHeight + unitRectangle.Top;

            DrawUnit(slot, unitRectangle, ref surface);
        }
    }

    // AoWPartyJoin.pas:211
    public void U1MouseDown(MouseButton button, ShiftStates shift, int x, int y, int slot)
    {
        if (ValidateJoin())
        {
            int count = _units.Count;
            if (slot < count)
            {
                Troop? troop = _units.ItemOrNull(slot);
                UI.General.SelectedUnit = troop;
                if (button == MouseButton.Left)
                {
                    _detailsOpen = true;
                    UI.UnitWindow.ShowUnit();
                    UI.UnitWindow.MainWindow.Priority = Window.Priority + 1;
                }
            }
        }
    }

    // AoWPartyJoin.pas:226
    public void DlgHide() => FinishDialog();

    // AoWPartyJoin.pas:231
    public void DlgKeyDown(in VirtualKey key, ShiftStates shift)
    {
        if (key == VirtualKey.Escape)
        {
            Window.Visible = false;
        }
    }

    internal static void ResetPartyJoin(PartyJoinDialog dialog)
    {
        EventWindows.CloseForNextLog(dialog.Window, holdsLog: () => dialog.JoinEventOrNull is not null, finish: dialog.FinishDialog);
        dialog.LeftButton.Visible = true;
        dialog.MiddleButton.Visible = true;
        dialog.RightButton.Visible = true;
        string partyJoin = dialog.UI.Engine.TranslateResourceString(GameText.PartyJoinText);
        dialog.TitleLabel.Text = partyJoin;
    }

    internal static void UpdatePartyJoin(PartyJoinDialog dialog)
    {
        if (dialog.ValidateJoin())
        {
            dialog._units.Clear();
            // ValidateJoin read the offer.
            dialog._faceUnit = dialog.UI.Engine.StrategicMap.UnitControl.FindUnitInPlay(dialog.JoinEvent.FirstUnitId);
            dialog._selection = dialog.JoinEvent.SelectJoinUnits(dialog._units);
            string text = dialog.JoinEvent.JoinMessage.Text;
            dialog.JoinMemo.Items.Text = text;
        }
    }

    internal static void ShowPartyJoin(PartyJoinDialog dialog, NegotiateRequestEventLog eventLog, ExecuteDoneEvent? done)
    {
        ResetPartyJoin(dialog);
        dialog.Window.HasSubject = () => dialog.JoinEventOrNull is null || dialog.IsOfferValid();
        dialog.Window.Visible = true;
        dialog.JoinEvent = eventLog;
        dialog._done = done;
        string accept = dialog.UI.Engine.TranslateResourceString(GameText.AcceptText);
        dialog.LeftButton.Text = accept;
        string attack = dialog.UI.Engine.TranslateResourceString(GameText.AttackText);
        dialog.MiddleButton.Text = attack;
        string cancel = dialog.UI.Engine.TranslateResourceString(GameText.CancelText);
        dialog.RightButton.Text = cancel;
        UpdatePartyJoin(dialog);
        dialog.UI.Engine.StrategicMap.TutorialControl.ShowMessage(70, isImmediate: true, isShownOnce: true);
    }

    internal static void ShowPrisonersJoin(PartyJoinDialog dialog, PrisonersJoinEventLog eventLog, ExecuteDoneEvent? done)
    {
        ResetPartyJoin(dialog);
        dialog.Window.HasSubject = () => dialog.JoinEventOrNull is null || dialog.IsOfferValid();
        dialog.Window.Visible = true;
        string prisonerLiberation = dialog.UI.Engine.TranslateResourceString(Dungeon.PrisonerLiberationText);
        dialog.TitleLabel.Text = prisonerLiberation;
        dialog.JoinEvent = eventLog;
        dialog._done = done;
        string accept = dialog.UI.Engine.TranslateResourceString(GameText.AcceptText);
        dialog.LeftButton.Text = accept;
        dialog.MiddleButton.Visible = false;
        string reject = dialog.UI.Engine.TranslateResourceString(GameText.RejectText);
        dialog.RightButton.Text = reject;
        UpdatePartyJoin(dialog);
    }
}
