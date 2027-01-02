// Translated from AoWHeroJoinDlg.pas.
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Aow.Engine.Collections;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Game.Units;
using Aow.Rtl;

namespace Aow.Game.UI.Dialogs;

// done callback, join event, details flag, selection mask, unit list, face unit
public sealed partial class HeroJoinDialog(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Panel UnitPanel { get; private set; } = null!;
    public Button MiddleButton { get; private set; } = null!;
    public Button RightButton { get; private set; } = null!;
    public Button LeftButton { get; private set; } = null!;
    public Window Window { get; private set; } = null!;
    public Label HeroNameLabel { get; private set; } = null!;
    public Label HeroLevelLabel { get; private set; } = null!;
    public Image FaceFrame { get; private set; } = null!;
    public Memo JoinMemo { get; private set; } = null!;

    private ExecuteDoneEvent? _done;

    // The log that the open window shows. The three Show methods set it and the hide clears it.
    [AllowNull]
    private JoinEventLog JoinEvent { get; set; }

    private JoinEventLog? JoinEventOrNull => JoinEvent;

    private bool _detailsOpen;
    private TroopSelection _selection;
    // HeroJoinDialogCreate sets it.
    private UnitUserList _units = null!;
    // UpdateHeroJoin sets it before the window opens, and the end of the offer clears it.
    private Hero? _faceUnit;

    // AoWHeroJoinDlg.pas:68
    // The offering hero has to be in play too. The face, the level and the name read it, and the
    // original faults on a hero that left play while the log waited (deviations.md).
    public bool ValidateJoin()
    {
        bool isOfferValid = IsOfferValid();
        if (!isOfferValid)
        {
            Window.Visible = false;
        }

        return isOfferValid;
    }

    private bool IsOfferValid() => JoinEventOrNull is not null && JoinEvent.Validate() && UI.Engine.StrategicMap.UnitControl.FindUnitInPlay<Hero>(JoinEvent.FirstUnitId) is not null;

    // AoWHeroJoinDlg.pas:74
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
        // The Show method sets the callback and the log together.
        done?.Invoke(eventLog!);
    }

    // AoWHeroJoinDlg.pas:94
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
            info.Direction = UnitHexSprite.DefaultDirection;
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

    // AoWHeroJoinDlg.pas:122
    public void HeroJoinDialogCreate() => _units = new UnitUserList(null) { Holder = UI.Engine };

    // AoWHeroJoinDlg.pas:127
    // A session without create events never made the list.
    public void HeroJoinDialogDestroy() => _units?.Dispose();

    // AoWHeroJoinDlg.pas:132
    public void LeftBtnClick()
    {
        if (ValidateJoin())
        {
            UI.General.PlayButtonSound(ButtonSound.Click);
            if (UI.Engine.StrategicMap.WarnUnlessAllowed(JoinEvent.Accept()))
            {
                Window.Visible = false;
            }
        }
    }

    // AoWHeroJoinDlg.pas:144
    public void MiddleBtnClick()
    {
        if (ValidateJoin())
        {
            UI.General.PlayButtonSound(ButtonSound.Click);
            if (UI.Engine.StrategicMap.WarnUnlessAllowed(JoinEvent.Reject()))
            {
                Window.Visible = false;
            }
        }
    }

    // AoWHeroJoinDlg.pas:156
    public void RightBtnClick()
    {
        if (ValidateJoin())
        {
            UI.General.PlayButtonSound(ButtonSound.Click);
            Window.Visible = false;
        }
    }

    // AoWHeroJoinDlg.pas:165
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

    // AoWHeroJoinDlg.pas:179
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

    // AoWHeroJoinDlg.pas:196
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

    // AoWHeroJoinDlg.pas:211
    public void DlgHide() => FinishDialog();

    // AoWHeroJoinDlg.pas:216
    public void DlgKeyDown(in VirtualKey key, ShiftStates shift)
    {
        if (key == VirtualKey.Escape)
        {
            Window.Visible = false;
        }
    }

    internal static void UpdateHeroJoin(HeroJoinDialog dialog)
    {
        if (dialog.ValidateJoin())
        {
            dialog._units.Clear();
            // ValidateJoin found the hero.
            dialog._faceUnit = dialog.UI.Engine.StrategicMap.UnitControl.FindUnitInPlay<Hero>(dialog.JoinEvent.FirstUnitId)!;
            dialog._selection = dialog.JoinEvent.SelectJoinUnits(dialog._units);
            int level = dialog._faceUnit.GetLevel();
            string levelText = AbilityRules.Format(dialog.UI.Engine.TranslateResourceString(GameText.LevelFormat), arguments: [level.ToString(CultureInfo.InvariantCulture)]);
            dialog.HeroLevelLabel.Text = levelText;
            dialog.HeroNameLabel.Text = dialog._faceUnit.HeroName;
            string text = dialog.JoinEvent.JoinMessage.Text;
            dialog.JoinMemo.Items.Text = text;
        }
    }

    private static void ShowOffer(HeroJoinDialog dialog)
    {
        UpdateHeroJoin(dialog);
        if (dialog.JoinEventOrNull is null)
        {
            return;
        }

        if (!dialog.IsOfferValid())
        {
            // The window was hidden already, so its hide event did not end the offer.
            dialog.FinishDialog();
            return;
        }

        dialog.Window.HasSubject = () => dialog.JoinEventOrNull is null || dialog.IsOfferValid();
        dialog.Window.Visible = true;
    }

    internal static void ShowHeroJoin(HeroJoinDialog dialog, HeroJoinEventLog eventLog, ExecuteDoneEvent? done)
    {
        ResetHeroJoin(dialog);
        dialog.JoinEvent = eventLog;
        dialog._done = done;
        string accept = dialog.UI.Engine.TranslateResourceString(GameText.AcceptText);
        dialog.LeftButton.Text = accept;
        dialog.MiddleButton.Visible = false;
        string cancel = dialog.UI.Engine.TranslateResourceString(GameText.CancelText);
        dialog.RightButton.Text = cancel;
        ShowOffer(dialog);
    }

    internal static void ShowHeroNegotiation(HeroJoinDialog dialog, NegotiateRequestEventLog eventLog, ExecuteDoneEvent? done)
    {
        ResetHeroJoin(dialog);
        dialog.JoinEvent = eventLog;
        dialog._done = done;
        string accept = dialog.UI.Engine.TranslateResourceString(GameText.AcceptText);
        dialog.LeftButton.Text = accept;
        string attack = dialog.UI.Engine.TranslateResourceString(GameText.AttackText);
        dialog.MiddleButton.Text = attack;
        string cancel = dialog.UI.Engine.TranslateResourceString(GameText.CancelText);
        dialog.RightButton.Text = cancel;
        ShowOffer(dialog);
    }

    internal static void ResetHeroJoin(HeroJoinDialog dialog)
    {
        EventWindows.CloseForNextLog(dialog.Window, holdsLog: () => dialog.JoinEventOrNull is not null, finish: dialog.FinishDialog);
        dialog.LeftButton.Visible = true;
        dialog.MiddleButton.Visible = true;
        dialog.RightButton.Visible = true;
    }

    internal static void ShowPrisonerHero(HeroJoinDialog dialog, PrisonersJoinEventLog eventLog, ExecuteDoneEvent? done)
    {
        ResetHeroJoin(dialog);
        dialog.JoinEvent = eventLog;
        dialog._done = done;
        string accept = dialog.UI.Engine.TranslateResourceString(GameText.AcceptText);
        dialog.LeftButton.Text = accept;
        dialog.MiddleButton.Visible = false;
        string reject = dialog.UI.Engine.TranslateResourceString(GameText.RejectText);
        dialog.RightButton.Text = reject;
        ShowOffer(dialog);
    }
}
