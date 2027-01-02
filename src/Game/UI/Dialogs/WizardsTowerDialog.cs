// Translated from AoWWizardsTowerDlg.pas.
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Aow.Engine.Collections;
using Aow.Game.Draw;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Game.World.Structures;
using Aow.Rtl;
using Aow.Rtl.Host;

namespace Aow.Game.UI.Dialogs;

// completion callback. tower-entry event
public sealed partial class WizardsTowerDialog(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Window Window { get; private set; } = null!;
    public Label SpellNameLabel { get; private set; } = null!;
    public Label SpellClassLabel { get; private set; } = null!;
    public Label SpellCostLabel { get; private set; } = null!;
    public Memo ResearchMemo { get; private set; } = null!;
    public Label PriceLabel { get; private set; } = null!;

    private ExecuteDoneEvent? _close;

    // The log that the open window shows. ShowTower sets it and the hide clears it.
    [AllowNull]
    private EnterWizardsTowerEventLog Event { get; set; }

    private EnterWizardsTowerEventLog? EventOrNull => Event;

    // AoWWizardsTowerDlg.pas:54
    public void ClearEvent()
    {
        Window.Visible = false;
        ExecuteDoneEvent? notify = _close;
        EnterWizardsTowerEventLog? eventLog = EventOrNull;
        _close = null;
        Event = null;
        // The dialog stores the callback and its event together.
        notify?.Invoke(eventLog!);

        UI.Engine.StrategicMap.TutorialControl.ShowMessage(69, isImmediate: true, isShownOnce: true);
    }

    // AoWWizardsTowerDlg.pas:67
    public void CancelBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        Window.Visible = false;
    }

    // AoWWizardsTowerDlg.pas:73
    public void BuyBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (UI.Engine.StrategicMap.WarnUnlessAllowed(Event.Tower.Buy(UI.Engine.StrategicMap.SeatedPlayer)))
        {
            Window.Visible = false;
        }
    }

    // AoWWizardsTowerDlg.pas:82
    public void DlgHide() => ClearEvent();

    // AoWWizardsTowerDlg.pas:87
    public void SpellIcnDraw(Image sender, LockedSurface lockedSurface)
    {
        if (EventOrNull is null)
        {
            return;
        }

        WizardsTower wizardsTower = Event.Tower;
        if (wizardsTower.SpellId is not null)
        {
            Spell? spell = UI.Engine.GamePack.SpellControl.FindSpell(SpellId.FromInt32(SpellIdExtensions.ToOriginal(wizardsTower.SpellId)));
            if (spell is not null)
            {
                if (spell.CastImages.ItemOrNull(UIGraphics.SpellCastIcon) is not null)
                {
                    int x = sender.Window.AbsoluteLeft;
                    int y = sender.Window.AbsoluteTop;
                    _ = spell.CastImages.Show(UIGraphics.SpellCastIcon, sender.WinLeft + x, sender.WinTop + y, frame: 0, lockedSurface);
                }
            }
        }
    }

    // AoWWizardsTowerDlg.pas:101
    public void DlgKeyDown(in VirtualKey key, ShiftStates shift)
    {
        if (key == VirtualKey.Escape)
        {
            Window.Visible = false;
        }
    }

    internal static void ShowTower(WizardsTowerDialog dialog, EnterWizardsTowerEventLog eventLog, ExecuteDoneEvent? done)
    {
        EventWindows.CloseForNextLog(dialog.Window, holdsLog: () => dialog.EventOrNull is not null, finish: dialog.ClearEvent);
        dialog._close = done;
        dialog.Event = eventLog;
        WizardsTower tower = dialog.Event.Tower;
        if (tower.SpellId is not null && dialog.Event.Tower.BuyCost() is { } buyCost)
        {
            string priceText = AbilityRules.Format(dialog.UI.Engine.TranslateResourceString(GameText.ForGoldFormat), arguments: [buyCost.ToString(CultureInfo.InvariantCulture)]);
            // The shipped game ends this price with a comma. That is a slip. The port uses a full stop unless the original-bug switch is on (deviations.md section 117).
            dialog.PriceLabel.Text = GateSwitches.EmulateOriginalBugs ? $"{priceText}," : $"{priceText}.";
            Spell? spell = dialog.UI.Engine.GamePack.SpellControl[SpellId.FromInt32(SpellIdExtensions.ToOriginal(tower.SpellId))];
            dialog.SpellNameLabel.Text = spell.SpellName;
            string magicSphere = dialog.UI.Engine.TranslateResourceString(GameTables.MagicSphereTexts[(int)spell.MagicSphere]);
            string level = dialog.UI.Engine.TranslateResourceString(GameText.LevelText);
            dialog.SpellClassLabel.Text = $"{magicSphere}, {level} {spell.SpellLevel.ToString(CultureInfo.InvariantCulture)}";
            string castingCost = dialog.UI.Engine.TranslateResourceString(GameText.CastingCostText);
            string mana = dialog.UI.Engine.TranslateResourceString(GameText.ManaText);
            dialog.SpellCostLabel.Text = $"{castingCost}: {spell.CastingManaWithOriginalSlip.ToString(CultureInfo.InvariantCulture)} {mana}";
            string text = spell.SpellText.Text;
            dialog.ResearchMemo.Items.Text = text;
        }
        else
        {
            dialog.PriceLabel.Text = "";
            string none = dialog.UI.Engine.TranslateResourceString(GameText.NoneText);
            dialog.SpellNameLabel.Text = none;
            dialog.SpellClassLabel.Text = "";
            dialog.SpellCostLabel.Text = "";
            dialog.ResearchMemo.Items.Text = "";
        }

        dialog.Window.Visible = true;
    }
}
