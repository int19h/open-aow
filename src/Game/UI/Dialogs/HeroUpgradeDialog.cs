// Translated from AoWHeroUpgradeDlg.pas.
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Aow.Engine.Nodes;
using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Events;
using Aow.Game.Magic;
using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Rtl;
using static Aow.Rtl.IntegerObjects;

namespace Aow.Game.UI.Dialogs;

// close callback, referenced hero, list sort orders, live hero, editable copy
public sealed partial class HeroUpgradeDialog(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Window Window { get; private set; } = null!;
    public Label HeaderLabel { get; private set; } = null!;
    public ListBox AvailableAbilitiesList { get; private set; } = null!;
    public VerticalScrollBar AvailableAbilitiesScrollBar { get; private set; } = null!;
    public ListBox SelectedAbilitiesList { get; private set; } = null!;
    public VerticalScrollBar SelectedAbilitiesScrollBar { get; private set; } = null!;
    public ListBox AvailableAbilitiesCostList { get; private set; } = null!;
    public Edit UnitNameEdit { get; private set; } = null!;
    public Panel TopPanel { get; private set; } = null!;
    public Label AttackValueLabel { get; private set; } = null!;
    public Label DamageValueLabel { get; private set; } = null!;
    public Label DefenseValueLabel { get; private set; } = null!;
    public Label ResistanceValueLabel { get; private set; } = null!;
    public Label HitsValueLabel { get; private set; } = null!;
    public Label MovesValueLabel { get; private set; } = null!;
    public Label AttackAddedLabel { get; private set; } = null!;
    public Label DamageAddedLabel { get; private set; } = null!;
    public Label DefenseAddedLabel { get; private set; } = null!;
    public Label ResistanceAddedLabel { get; private set; } = null!;
    public Label HitsAddedLabel { get; private set; } = null!;
    public Label MovesAddedLabel { get; private set; } = null!;
    public Label AttackBaseLabel { get; private set; } = null!;
    public Label DamageBaseLabel { get; private set; } = null!;
    public Label DefenseBaseLabel { get; private set; } = null!;
    public Label ResistanceBaseLabel { get; private set; } = null!;
    public Label HitsBaseLabel { get; private set; } = null!;
    public Label MovesBaseLabel { get; private set; } = null!;
    public ListBox SelectedAbilitiesCostList { get; private set; } = null!;
    public Label LevelLabel { get; private set; } = null!;
    public Label SkillPointsLabel { get; private set; } = null!;

    private ExecuteDoneEvent? _close;

    // The log that the open window shows. ShowHeroUpgrade sets it and the hide clears it.
    [AllowNull]
    private HeroUpgradeEventLog ReferencedHero { get; set; }

    private HeroUpgradeEventLog? ReferencedHeroOrNull => ReferencedHero;

    private AbilityListSort _selectedSort;
    private AbilityListSort _availableSort;

    // The hero in play. ValidateHero sets it, and closes the window when the hero is gone.
    [AllowNull]
    private Hero Hero { get; set; }

    private Hero? HeroOrNull => Hero;

    // The copy that the open window edits. ShowHeroUpgrade sets it and the hide clears it.
    [AllowNull]
    private Hero EditedHero { get; set; }

    private Hero? EditedHeroOrNull => EditedHero;

    // AoWHeroUpgradeDlg.pas:287
    public void ClearHero()
    {
        ExecuteDoneEvent? onClose = _close;
        HeroUpgradeEventLog? hero = ReferencedHeroOrNull;
        _close = null;
        ReferencedHero = null;
        Hero? editedHero = EditedHeroOrNull;
        TeardownSequence teardown = new();
        // The Show method sets the callback and the log together.
        teardown.Step("close callback", step: () => onClose?.Invoke(hero!));
        teardown.Step("edited hero", step: () => editedHero?.Dispose());
        EditedHero = null;
        teardown.Finish();
    }

    // AoWHeroUpgradeDlg.pas:280
    public bool ValidateHero()
    {
        Hero = UI.Engine.StrategicMap.UnitControl.FindUnitInPlay<Hero>(ReferencedHero.UnitId);
        bool heroInPlay = HeroOrNull is not null;
        if (!heroInPlay)
        {
            Window.Visible = false;
        }

        return heroInPlay;
    }

    // AoWHeroUpgradeDlg.pas:257
    public void UpdateStatistics()
    {
        int inherentAttack = Hero.InherentAttack;
        AttackBaseLabel.Text = inherentAttack.ToString(CultureInfo.InvariantCulture);
        int inherentDefense = Hero.InherentDefense;
        DefenseBaseLabel.Text = inherentDefense.ToString(CultureInfo.InvariantCulture);
        int inherentDamage = Hero.InherentDamage;
        DamageBaseLabel.Text = inherentDamage.ToString(CultureInfo.InvariantCulture);
        int inherentResistance = Hero.InherentResistance;
        ResistanceBaseLabel.Text = inherentResistance.ToString(CultureInfo.InvariantCulture);
        int hits = Hero.Hits;
        HitsBaseLabel.Text = hits.ToString(CultureInfo.InvariantCulture);
        int moves = Hero.Moves;
        MovesBaseLabel.Text = moves.ToString(CultureInfo.InvariantCulture);
        AttackAddedLabel.Text = (EditedHero.UnitAttack - Hero.UnitAttack).ToString(CultureInfo.InvariantCulture);
        DefenseAddedLabel.Text = (EditedHero.UnitDefense - Hero.UnitDefense).ToString(CultureInfo.InvariantCulture);
        DamageAddedLabel.Text = (EditedHero.UnitDamage - Hero.UnitDamage).ToString(CultureInfo.InvariantCulture);
        ResistanceAddedLabel.Text = (EditedHero.UnitResistance - Hero.UnitResistance).ToString(CultureInfo.InvariantCulture);
        HitsAddedLabel.Text = (EditedHero.UnitHits - Hero.UnitHits).ToString(CultureInfo.InvariantCulture);
        MovesAddedLabel.Text = (EditedHero.UnitMoves - Hero.UnitMoves).ToString(CultureInfo.InvariantCulture);
        int fEditedHeroInherentAttack = EditedHero.InherentAttack;
        AttackValueLabel.Text = fEditedHeroInherentAttack.ToString(CultureInfo.InvariantCulture);
        int fEditedHeroInherentDefense = EditedHero.InherentDefense;
        DefenseValueLabel.Text = fEditedHeroInherentDefense.ToString(CultureInfo.InvariantCulture);
        int fEditedHeroInherentDamage = EditedHero.InherentDamage;
        DamageValueLabel.Text = fEditedHeroInherentDamage.ToString(CultureInfo.InvariantCulture);
        int fEditedHeroInherentResistance = EditedHero.InherentResistance;
        ResistanceValueLabel.Text = fEditedHeroInherentResistance.ToString(CultureInfo.InvariantCulture);
        int fEditedHeroHits = EditedHero.Hits;
        HitsValueLabel.Text = fEditedHeroHits.ToString(CultureInfo.InvariantCulture);
        int fEditedHeroMoves = EditedHero.Moves;
        MovesValueLabel.Text = fEditedHeroMoves.ToString(CultureInfo.InvariantCulture);
        int skillPoints = EditedHero.GetSkillPoints();
        int fHeroSkillPoints = Hero.GetSkillPoints();
        SkillPointsLabel.Text = $"{skillPoints.ToString(CultureInfo.InvariantCulture)}/{fHeroSkillPoints.ToString(CultureInfo.InvariantCulture)}";
    }

    // AoWHeroUpgradeDlg.pas:252
    public void RefreshStatistics() => UpdateStatistics();

    // AoWHeroUpgradeDlg.pas:242
    public void SortSelected()
    {
        switch (_selectedSort)
        {
            case AbilityListSort.NameAscending:
                SelectedAbilitiesList.Items.SortStringsAscending(linkedStrings: [SelectedAbilitiesCostList.Items]);
                break;
            case AbilityListSort.NameDescending:
                SelectedAbilitiesList.Items.SortStringsDescending(linkedStrings: [SelectedAbilitiesCostList.Items]);
                break;
            case AbilityListSort.CostAscending:
                SelectedAbilitiesCostList.Items.SortStringsNumericalAscending(linkedStrings: [SelectedAbilitiesList.Items]);
                break;
            case AbilityListSort.CostDescending:
                SelectedAbilitiesCostList.Items.SortStringsNumericalDescending(linkedStrings: [SelectedAbilitiesList.Items]);
                break;
            default:
                break;
        }
    }

    // AoWHeroUpgradeDlg.pas:232
    public void SortAvailable()
    {
        switch (_availableSort)
        {
            case AbilityListSort.NameAscending:
                AvailableAbilitiesList.Items.SortStringsAscending(linkedStrings: [AvailableAbilitiesCostList.Items]);
                break;
            case AbilityListSort.NameDescending:
                AvailableAbilitiesList.Items.SortStringsDescending(linkedStrings: [AvailableAbilitiesCostList.Items]);
                break;
            case AbilityListSort.CostAscending:
                AvailableAbilitiesCostList.Items.SortStringsNumericalAscending(linkedStrings: [AvailableAbilitiesList.Items]);
                break;
            case AbilityListSort.CostDescending:
                AvailableAbilitiesCostList.Items.SortStringsNumericalDescending(linkedStrings: [AvailableAbilitiesList.Items]);
                break;
            default:
                break;
        }
    }

    // AoWHeroUpgradeDlg.pas:170
    public void RefreshAbilities()
    {
        AvailableAbilitiesList.Items.Clear();
        AvailableAbilitiesCostList.Items.Clear();
        foreach (CatalogSlot<Ability?> abilityRow in CatalogSequence.Range(UI.Engine.GamePack.AbilityControl.Abilities, first: 1, last: UI.Engine.GamePack.AbilityControl.Count - 1))
        {
            int abilityIndex = abilityRow.Slot;
            Ability? ability = UI.Engine.GamePack.AbilityControl[AbilityId.FromInt32(abilityIndex)];
            if (ability is not null && ability.CanExpand(EditedHero) && ability.SelectionTypes.Contains(AbilitySelectionTypes.HeroUpgrade))
            {
                string expandName = ability.ExpandName(EditedHero);
                _ = AvailableAbilitiesList.Items.AddObject(expandName, item: IntToObject(abilityIndex));
                int expandCost = ability.ExpandCost(EditedHero);
                _ = AvailableAbilitiesCostList.Items.Add(expandCost.ToString(CultureInfo.InvariantCulture));
            }
        }

        SelectedAbilitiesList.Items.Clear();
        SelectedAbilitiesCostList.Items.Clear();
        foreach (Ability ownAbility in EditedHero.OwnAbilities)
        {
            AbilityId abilityId = ownAbility.AbilityId;
            // The list leaves Walking out, because every hero walks.
            if (abilityId != AbilityId.Walking && EditedHero.GetInherentAbility(abilityId))
            {
                string name = ownAbility.GetName(EditedHero);
                string cost;
                if (Hero.GetOwnAbilityEnabled(abilityId) && Hero.GetInherentAbilityLevel(abilityId) == EditedHero.GetInherentAbilityLevel(abilityId))
                {
                    name = $"{name} ({UI.Engine.TranslateResourceString(GameText.FixedText)})";
                    cost = "-";
                }
                else
                {
                    cost = (ownAbility.GetSkillPoints(EditedHero) - ownAbility.GetSkillPoints(Hero)).ToString(CultureInfo.InvariantCulture);
                }

                _ = SelectedAbilitiesCostList.Items.Add(cost);
                _ = SelectedAbilitiesList.Items.AddObject(name, item: IntToObject(abilityId.Value));
            }
        }

        int count = AvailableAbilitiesList.Items.Count;
        AvailableAbilitiesScrollBar.Max = count - 1;
        int itemsCount = SelectedAbilitiesList.Items.Count;
        SelectedAbilitiesScrollBar.Max = itemsCount - 1;
        SortAvailable();
        SortSelected();
    }

    // AoWHeroUpgradeDlg.pas:226
    public void SetAvailableIndex(int index)
    {
        AvailableAbilitiesList.Selected = index;
        AvailableAbilitiesCostList.Selected = index;
    }

    // AoWHeroUpgradeDlg.pas:220
    public void SetSelectedIndex(int index)
    {
        SelectedAbilitiesList.Selected = index;
        SelectedAbilitiesCostList.Selected = index;
    }

    // AoWHeroUpgradeDlg.pas:212
    public bool CanAddAbility(AbilityId abilityId)
    {
        GamePack gamePack = UI.Engine.GamePack;
        return gamePack.AbilityControl[abilityId].CanExpand(EditedHero) && gamePack.AbilityControl[abilityId].ExpandCost(EditedHero) <= EditedHero.GetSkillPoints();
    }

    // AoWHeroUpgradeDlg.pas:302
    public void CloseClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        Window.Visible = false;
    }

    // AoWHeroUpgradeDlg.pas:308
    public void FaceFramePreDraw(UIComponent sender, LockedSurface lockedSurface)
    {
        if (ValidateHero())
        {
            UIComponent image = sender;
            Rect faceRectangle = new(TopPanel.AbsoluteLeft + image.WinLeft + 2, TopPanel.AbsoluteTop + image.WinTop, TopPanel.AbsoluteLeft + image.WinLeft + image.WinWidth - 2, TopPanel.AbsoluteTop + image.WinTop + image.WinHeight - 2);

            Hero.GetFace()?.ShowStretched(faceRectangle, lockedSurface);
        }
    }

    // AoWHeroUpgradeDlg.pas:323
    public void AttUpClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        EditedHero.SetUnitAttack((EditedHero.UnitAttack + 1).TruncateToSByte());
        RefreshStatistics();
    }

    // AoWHeroUpgradeDlg.pas:330
    public void AttDnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (EditedHero.UnitAttack != Hero.UnitAttack)
        {
            EditedHero.SetUnitAttack((EditedHero.UnitAttack - 1).TruncateToSByte());
        }

        RefreshStatistics();
    }

    // AoWHeroUpgradeDlg.pas:338
    public void DefUpClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        EditedHero.SetUnitDefense((EditedHero.UnitDefense + 1).TruncateToSByte());
        RefreshStatistics();
    }

    // AoWHeroUpgradeDlg.pas:345
    public void DefDnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (EditedHero.UnitDefense != Hero.UnitDefense)
        {
            EditedHero.SetUnitDefense((EditedHero.UnitDefense - 1).TruncateToSByte());
        }

        RefreshStatistics();
    }

    // AoWHeroUpgradeDlg.pas:353
    public void DamUpClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        EditedHero.SetUnitDamage((EditedHero.UnitDamage + 1).TruncateToSByte());
        RefreshStatistics();
    }

    // AoWHeroUpgradeDlg.pas:360
    public void DamDnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (EditedHero.UnitDamage != Hero.UnitDamage)
        {
            EditedHero.SetUnitDamage((EditedHero.UnitDamage - 1).TruncateToSByte());
        }

        RefreshStatistics();
    }

    // AoWHeroUpgradeDlg.pas:368
    public void ResUpClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        EditedHero.SetUnitResistance((EditedHero.UnitResistance + 1).TruncateToSByte());
        RefreshStatistics();
    }

    // AoWHeroUpgradeDlg.pas:375
    public void ResDnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (EditedHero.UnitResistance != Hero.UnitResistance)
        {
            EditedHero.SetUnitResistance((EditedHero.UnitResistance - 1).TruncateToSByte());
        }

        RefreshStatistics();
    }

    // AoWHeroUpgradeDlg.pas:383
    public void HitUpClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        EditedHero.SetUnitHits((EditedHero.UnitHits + 1).TruncateToSByte());
        RefreshStatistics();
    }

    // AoWHeroUpgradeDlg.pas:390
    public void HitDnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (EditedHero.UnitHits != Hero.UnitHits)
        {
            EditedHero.SetUnitHits((EditedHero.UnitHits - 1).TruncateToSByte());
        }

        RefreshStatistics();
    }

    // AoWHeroUpgradeDlg.pas:398
    public void MovUpClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        EditedHero.SetUnitMoves((EditedHero.UnitMoves + 1).TruncateToSByte());
        RefreshStatistics();
    }

    // AoWHeroUpgradeDlg.pas:405
    public void MovDnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (EditedHero.UnitMoves != Hero.UnitMoves)
        {
            EditedHero.SetUnitMoves((EditedHero.UnitMoves - 1).TruncateToSByte());
        }

        RefreshStatistics();
    }

    // AoWHeroUpgradeDlg.pas:413
    public void SelectedAbilitiesChange() => SetSelectedIndex(SelectedAbilitiesList.Selected);

    // AoWHeroUpgradeDlg.pas:418
    public void SelectedAbilitiesCostChange() => SetSelectedIndex(SelectedAbilitiesCostList.Selected);

    // AoWHeroUpgradeDlg.pas:423
    public void SelectedAbilitiesSBChange()
    {
        SelectedAbilitiesList.ListOffset = SelectedAbilitiesScrollBar.Position;
        SelectedAbilitiesCostList.ListOffset = SelectedAbilitiesScrollBar.Position;
    }

    // AoWHeroUpgradeDlg.pas:429
    public void AvailableAbilitiesChange() => SetAvailableIndex(AvailableAbilitiesList.Selected);

    // AoWHeroUpgradeDlg.pas:434
    public void AvailableAbilitiesCostChange() => SetAvailableIndex(AvailableAbilitiesCostList.Selected);

    // AoWHeroUpgradeDlg.pas:439
    public void AvailableAbilitiesSBChange()
    {
        AvailableAbilitiesList.ListOffset = AvailableAbilitiesScrollBar.Position;
        AvailableAbilitiesCostList.ListOffset = AvailableAbilitiesScrollBar.Position;
    }

    // AoWHeroUpgradeDlg.pas:445
    public void AddAbilityBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        ListBox list = AvailableAbilitiesList;
        int index = list.Selected;
        if (index != -1)
        {
            int abilityId = ObjectToInt(list.Items.Objects[index]);
            if (CanAddAbility(AbilityId.FromInt32(abilityId)))
            {
                _ = EditedHero.ExpandAbility(AbilityId.FromInt32(abilityId));
                RefreshAbilities();
                RefreshStatistics();
            }
        }
    }

    // AoWHeroUpgradeDlg.pas:465
    public void RemoveBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        ListBox list = SelectedAbilitiesList;
        int index = list.Selected;
        if (index != -1)
        {
            int abilityId = ObjectToInt(list.Items.Objects[index]);
            if (Hero.GetInherentAbility(AbilityId.FromInt32(abilityId)))
            {
                if (Hero.GetInherentAbilityLevel(AbilityId.FromInt32(abilityId)) == EditedHero.GetInherentAbilityLevel(AbilityId.FromInt32(abilityId)))
                {
                    return;
                }
            }

            _ = EditedHero.RemoveAbility(AbilityId.FromInt32(abilityId));
            RefreshAbilities();
            RefreshStatistics();
        }
    }

    // AoWHeroUpgradeDlg.pas:485
    public void SelectedAbilitiesSortClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        _selectedSort = _selectedSort == AbilityListSort.NameAscending ? AbilityListSort.NameDescending : AbilityListSort.NameAscending;

        SortSelected();
    }

    // AoWHeroUpgradeDlg.pas:493
    public void SelectedAbilitiesCostSortClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        _selectedSort = _selectedSort == AbilityListSort.CostAscending ? AbilityListSort.CostDescending : AbilityListSort.CostAscending;

        SortSelected();
    }

    // AoWHeroUpgradeDlg.pas:501
    public void AvailableAbilitiesSortClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        _availableSort = _availableSort == AbilityListSort.NameAscending ? AbilityListSort.NameDescending : AbilityListSort.NameAscending;

        SortAvailable();
    }

    // AoWHeroUpgradeDlg.pas:509
    public void AvailableAbilityCostSortClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        _availableSort = _availableSort == AbilityListSort.CostAscending ? AbilityListSort.CostDescending : AbilityListSort.CostAscending;

        SortAvailable();
    }

    // AoWHeroUpgradeDlg.pas:517
    public void DoneClick()
    {
        if (ValidateHero())
        {
            if (!UI.Engine.StrategicMap.Players[Hero.Player].IsBusy)
            {
                HeroUpgradeTokenEvent eventValue = new(null) { Holder = UI.Engine };
                eventValue.Setup(Hero);
                eventValue.Attack = (EditedHero.UnitAttack - Hero.UnitAttack).TruncateToSByte();
                eventValue.Defense = (EditedHero.UnitDefense - Hero.UnitDefense).TruncateToSByte();
                eventValue.Damage = (EditedHero.UnitDamage - Hero.UnitDamage).TruncateToSByte();
                eventValue.Resistance = (EditedHero.UnitResistance - Hero.UnitResistance).TruncateToSByte();
                eventValue.Hits = (EditedHero.UnitHits - Hero.UnitHits).TruncateToSByte();
                eventValue.Moves = (EditedHero.UnitMoves - Hero.UnitMoves).TruncateToSByte();
                eventValue.Abilities.AssignAbility(EditedHero);
                TokenControl eventValueControl = UI.Engine.StrategicMap.TokenManager.GetTokenControl(Hero.Player);
                eventValueControl.AddEvent(eventValue);
                Window.Visible = false;
            }
        }
    }

    // AoWHeroUpgradeDlg.pas:539
    public void DlgHide() => ClearHero();

    // AoWHeroUpgradeDlg.pas:544
    public void AvailableAbilitiesMouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        if (button == MouseButton.Right && AvailableAbilitiesList.Selected != -1)
        {
            object? objectValue = AvailableAbilitiesList.Items.Objects[AvailableAbilitiesList.Selected];
            Ability? ability = UI.Engine.GamePack.AbilityControl[AbilityId.FromInt32(ObjectToInt(objectValue))];
            if (ability is not null)
            {
                UI.InfoBanner.ShowInfo(ability.GetName(null), description: ability.Description);
            }
        }
    }

    // AoWHeroUpgradeDlg.pas:556
    public void SelectedAbilitiesMouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        if (button == MouseButton.Right && SelectedAbilitiesList.Selected != -1)
        {
            object? objectValue = SelectedAbilitiesList.Items.Objects[SelectedAbilitiesList.Selected];
            Ability? ability = UI.Engine.GamePack.AbilityControl[AbilityId.FromInt32(ObjectToInt(objectValue))];
            if (ability is not null)
            {
                UI.InfoBanner.ShowInfo(ability.GetName(null), description: ability.Description);
            }
        }
    }

    // AoWHeroUpgradeDlg.pas:568
    public void DlgKeyDown(in VirtualKey key, ShiftStates shift)
    {
        if (key == VirtualKey.Escape)
        {
            Window.Visible = false;
        }
    }

    internal static void ShowHeroUpgrade(HeroUpgradeDialog dialog, HeroUpgradeEventLog eventValue, ExecuteDoneEvent? completed)
    {
        EventWindows.CloseForNextLog(dialog.Window, holdsLog: () => dialog.ReferencedHeroOrNull is not null, finish: dialog.ClearHero);
        dialog.ReferencedHero = eventValue;
        dialog._close = completed;
        if (dialog.ValidateHero())
        {
            dialog.EditedHero = dialog.Hero.Copy<Hero>(dialog.UI.Engine);
            dialog.UpdateStatistics();
            dialog.RefreshAbilities();
            dialog.UnitNameEdit.Text = dialog.Hero.HeroName;
            int level = dialog.Hero.GetLevel();
            string levelText = dialog.UI.Engine.TranslateResourceString(GameText.LevelText);
            dialog.LevelLabel.Text = $"{levelText} {level.ToString(CultureInfo.InvariantCulture)}";
            if (dialog.ReferencedHero.NewLevel - dialog.ReferencedHero.OldLevel > 1)
            {
                string format = AbilityRules.Format(dialog.UI.Engine.TranslateResourceString(GameText.MadeLevelsFormat), arguments: [dialog.Hero.HeroName, (dialog.ReferencedHero.NewLevel - dialog.ReferencedHero.OldLevel)]);
                dialog.HeaderLabel.Text = $"{format}!";
            }
            else
            {
                string format = AbilityRules.Format(dialog.UI.Engine.TranslateResourceString(GameText.MadeLevelFormat), arguments: [dialog.Hero.HeroName]);
                dialog.HeaderLabel.Text = $"{format}!";
            }

            dialog.Window.HasSubject = () => dialog.ReferencedHeroOrNull is null || dialog.UI.Engine.StrategicMap.UnitControl.FindUnitInPlay(dialog.ReferencedHero.UnitId) is not null;
            dialog.Window.Visible = true;
        }
        else
        {
            dialog.ClearHero();
        }
    }
}
