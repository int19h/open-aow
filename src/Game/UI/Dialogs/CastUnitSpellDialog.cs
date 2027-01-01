// Translated from AoWCastUnitSpellDlg.pas.
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Aow.Engine.Collections;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.Magic.Spells;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Game.Units;
using Aow.Graphics;
using Aow.Rtl;

namespace Aow.Game.UI.Dialogs;

// retained unit spell caster
public sealed partial class CastUnitSpellDialog(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Window Window { get; private set; } = null!;
    public Panel UnitPanel { get; private set; } = null!;
    public Panel TopPanel { get; private set; } = null!;
    public Label SpellUpkeepLabel { get; private set; } = null!;
    public Label SpellManaLabel { get; private set; } = null!;
    public Label CastingManaLabel { get; private set; } = null!;
    public Label SpellNameLabel { get; private set; } = null!;
    public Label CasterNameLabel { get; private set; } = null!;
    public Label CastingPointsLabel { get; private set; } = null!;
    public CheckBox Unit1CheckBox { get; private set; } = null!;
    public CheckBox Unit2CheckBox { get; private set; } = null!;
    public CheckBox Unit3CheckBox { get; private set; } = null!;
    public CheckBox Unit4CheckBox { get; private set; } = null!;
    public CheckBox Unit5CheckBox { get; private set; } = null!;
    public CheckBox Unit6CheckBox { get; private set; } = null!;
    public CheckBox Unit7CheckBox { get; private set; } = null!;
    public CheckBox Unit8CheckBox { get; private set; } = null!;
    public Image SpellFrame { get; private set; } = null!;
    public Image FaceFrame { get; private set; } = null!;
    public Label SelectionInfoLabel { get; private set; } = null!;

    // The caster that the open window shows. MapEvents.ShowUnitSpellCaster sets it and the hide clears it.
    [AllowNull] public UnitSpellCaster Caster { get; set; }
    public UnitSpellCaster? CasterOrNull => Caster;

    // AoWCastUnitSpellDlg.pas:79
    public void ClearCaster()
    {
        CasterOrNull?.Dispose();
        Caster = null;
    }

    // AoWCastUnitSpellDlg.pas:85
    public void DrawUnit(int index, int x, int y, ref LockedSurface surface)
    {
        UnitShowInfo info;
        if (index < Caster.TargetUnits.Count)
        {
            Rect oldClip = surface.ClipRectangle;
            Rect rectangle = new(x + UnitSlot.OpeningLeft, y + UnitSlot.OpeningTop, x + UnitSlot.OpeningRight, y + UnitSlot.OpeningBottom);
            if (!surface.TryNarrowClip(rectangle))
            {
                return;
            }

            Units.Alignment alignment = Caster.TargetUnits[index].GetAlignment();
            if ((int)alignment < UI.Graphics.UnitBackgrounds.Count)
            {
                LibraryImage? image = ImageDraw.Required(UI.Graphics.UnitBackgrounds, index: (int)alignment);
                image.ShowClipped(x + UnitSlot.CenterX - (image.Width / 2), y + UnitSlot.CenterY - (image.Height / 2), lockedSurface: surface);
            }

            info = default;
            info.Direction = UnitHexSprite.DefaultDirection;
            info.Overlays = UnitOverlayModes.HitPoints | UnitOverlayModes.Rank;
            _ = Caster.TargetUnits[index].Show(x - UnitSlot.UnitShiftX, y - 4, lockedSurface: surface, info);
            if (!Caster.ValidUnits.Contains(Caster.TargetUnits[index]))
            {
                LibraryImage? image = ImageDraw.Required(UI.Graphics.UnitBackgrounds, index: UIGraphics.InactiveUnitBackground);
                image.ShowClipped(x + UnitSlot.CenterX - (image.Width / 2), y + UnitSlot.CenterY - (image.Height / 2), lockedSurface: surface);
            }

            surface.ClipRectangle = oldClip;
        }
    }

    // AoWCastUnitSpellDlg.pas:111
    public void CloseClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        Window.Visible = false;
    }

    // AoWCastUnitSpellDlg.pas:117
    public void CastButClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (!Window.ValidateSubject())
        {
            return;
        }

        Verdict verdict = Caster.CanCast();
        if (verdict.IsAllowed)
        {
            _ = Caster.Cast();
            Window.Visible = false;
        }
        else
        {
            UI.Engine.StrategicMap.ShowRefusalMessage(verdict);
        }
    }

    // AoWCastUnitSpellDlg.pas:163
    public void FaceFramePreDraw(LockedSurface surface)
    {
        Rect faceRectangle = default;
        if (Caster.CasterUnit is { IsInUnitControl: true } casterUnit)
        {
            if (casterUnit.GetFace() is not null)
            {
                // The test above found the face.
                faceRectangle.Left = FaceFrame.WinLeft + TopPanel.AbsoluteLeft;
                faceRectangle.Right = faceRectangle.Left + FaceFrame.WinWidth;
                faceRectangle.Top = FaceFrame.WinTop + TopPanel.AbsoluteTop;
                faceRectangle.Bottom = faceRectangle.Top + FaceFrame.WinHeight;

                casterUnit.GetFace()!.ShowStretched(faceRectangle, lockedSurface: surface);
            }
        }
    }

    // AoWCastUnitSpellDlg.pas:188
    public void U1Draw()
    {
    }

    // AoWCastUnitSpellDlg.pas:191
    public void SpellFrPreDraw(LockedSurface surface)
    {
        Rect spellRectangle = default;
        if (CasterOrNull is not null)
        {
            Spell? spell = UI.Engine.GamePack.SpellControl[Caster.CasterSpellId];
            if (spell is not null)
            {
                spellRectangle.Left = SpellFrame.WinLeft + TopPanel.AbsoluteLeft;
                spellRectangle.Right = spellRectangle.Left + SpellFrame.WinWidth;
                spellRectangle.Top = SpellFrame.WinTop + TopPanel.AbsoluteTop;
                spellRectangle.Bottom = spellRectangle.Top + SpellFrame.WinHeight;

                if (spell.CastImages.ItemOrNull(UIGraphics.SpellCastIcon) is not null)
                {
                    _ = spell.CastImages.Show(UIGraphics.SpellCastIcon, spellRectangle.Left + 5, spellRectangle.Top + 15, frame: 0, lockedSurface: surface);
                }
            }
        }
    }

    // AoWCastUnitSpellDlg.pas:214
    public void DlgHide() => ClearCaster();

    // AoWCastUnitSpellDlg.pas:219
    public void DlgUpdate() => _ = Window.ValidateSubject();

    public void U1Change(CheckBox sender, int slot)
    {
        if (!Window.ValidateSubject())
        {
            return;
        }

        TroopSelection oldSelection = Caster.SelectedUnits;
        if (Caster.TargetUnits.ItemOrNull(slot) is { } troop)
        {
            Caster.SetSelection(sender.Checked
                ? Caster.AllowMultipleTargets ? oldSelection.Including(troop) : TroopSelection.Of(Caster.ValidUnits, selected: [troop])
                : oldSelection.Except(troop));
        }
        CheckBox[] checkBoxes = [Unit1CheckBox, Unit2CheckBox, Unit3CheckBox, Unit4CheckBox, Unit5CheckBox, Unit6CheckBox, Unit7CheckBox, Unit8CheckBox];
        for (int unitIndex = 0; unitIndex < checkBoxes.Length; unitIndex++)
        {
            checkBoxes[unitIndex].Checked = Caster.TargetUnits.ItemOrNull(unitIndex) is { } target && Caster.SelectedUnits.Contains(target);
        }

        if (!Caster.SelectedUnits.SameUnits(oldSelection))
        {
            UI.General.PlayButtonSound(sender.Checked ? ButtonSound.Check : ButtonSound.Uncheck);
        }

        if (Caster.SelectedUnits.IsEmpty)
        {
            SelectionInfoLabel.Text = "";
            return;
        }
        SelectionInfoLabel.TextColor = Caster.CanCast().IsAllowed ? Color.Black : new Color(149, 0, 0);
        // AoW.exe loads the two-byte separator
        int? requiredMana = Caster.GetRequiredMana();
        string requiredText = requiredMana is { } mana ? mana.ToString(CultureInfo.InvariantCulture) : "-1";
        SelectionInfoLabel.Text = $"{UI.Engine.TranslateResourceString(s_requiredManaText)}: {requiredText}";
    }

    // AoWCastUnitSpellDlg.pas:183
    public void U1PreDraw(CheckBox sender, LockedSurface surface, int slot)
        => DrawUnit(slot, UnitPanel.AbsoluteLeft + sender.WinLeft, UnitPanel.AbsoluteTop + sender.WinTop, ref surface);

    private static readonly string s_requiredManaText = "Required Mana";
}
