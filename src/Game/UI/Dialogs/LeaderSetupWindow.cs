// Translated from AoWLeaderSetup.pas.
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Game.Draw;
using Aow.Game.Magic;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Rtl;
using static Aow.Rtl.IntegerObjects;

namespace Aow.Game.UI.Dialogs;

// setup control, phase, fixed spheres, working leader, selected sort, available sort
public sealed partial class LeaderSetupWindow(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public ListBox SelectedAbilitiesList { get; private set; } = null!;
    public Panel Phase2Panel { get; private set; } = null!;
    public Panel LeaderMainPanel { get; private set; } = null!;
    public Button NextButton { get; private set; } = null!;
    public Button DefaultButton { get; private set; } = null!;
    public Button ClearButton { get; private set; } = null!;
    public Button PreviousButton { get; private set; } = null!;
    public ListBox AvailableAbilitiesList { get; private set; } = null!;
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
    public Label SkillPointsLabel { get; private set; } = null!;
    public Label UnitAttackLabel { get; private set; } = null!;
    public Label UnitDefenseLabel { get; private set; } = null!;
    public Label UnitMovesLabel { get; private set; } = null!;
    public Label UnitDamageLabel { get; private set; } = null!;
    public Label UnitResistanceLabel { get; private set; } = null!;
    public Label UnitHitsLabel { get; private set; } = null!;
    public Panel StatisticsPanel { get; private set; } = null!;
    public ListBox UnitAbilitiesList { get; private set; } = null!;
    public Panel AbilityPanel { get; private set; } = null!;
    public Label LeaderNameLabel { get; private set; } = null!;
    public Image LeftShield { get; private set; } = null!;
    public Image RightShield { get; private set; } = null!;
    public Image MainFace { get; private set; } = null!;
    public Panel Phase1Panel { get; private set; } = null!;
    public Edit NameEdit { get; private set; } = null!;
    public Label RaceLabel { get; private set; } = null!;
    public Label Phase1Header { get; private set; } = null!;
    public VerticalScrollBar AvailableAbilitiesScrollBar { get; private set; } = null!;
    public VerticalScrollBar SelectedAbilitiesScrollBar { get; private set; } = null!;
    public Panel Phase3Panel { get; private set; } = null!;
    public Button SelectDeathButton { get; private set; } = null!;
    public Button SelectLifeButton { get; private set; } = null!;
    public Button SelectFireButton { get; private set; } = null!;
    public Button SelectEarthButton { get; private set; } = null!;
    public Button SelectAirButton { get; private set; } = null!;
    public Button SelectWaterButton { get; private set; } = null!;
    public Button SelectedSphere4Button { get; private set; } = null!;
    public Button SelectedSphere3Button { get; private set; } = null!;
    public Button SelectedSphere2Button { get; private set; } = null!;
    public Button SelectedSphere1Button { get; private set; } = null!;
    public Button SelectedSphere5Button { get; private set; } = null!;
    public Button SelectedSphere6Button { get; private set; } = null!;
    public Button SelectedSphere7Button { get; private set; } = null!;
    public Label SelectedSpheresLabel { get; private set; } = null!;
    public Label LeaderLabel { get; private set; } = null!;
    public Label SideNameLabel { get; private set; } = null!;
    public ListBox SelectedAbilitiesCostList { get; private set; } = null!;
    public ListBox AvailableAbilitiesCostList { get; private set; } = null!;
    public Frame MainFaceFrame { get; private set; } = null!;
    public Label Phase2Header { get; private set; } = null!;
    public Label Phase3Header { get; private set; } = null!;
    public Panel LeaderPanel { get; private set; } = null!;
    public ComboBox RaceComboBox { get; private set; } = null!;

    // The setup that the open window edits. Execute sets it, and Finish and Cancel clear it.
    [AllowNull] public LeaderSetupControl Setup { get; set; }
    public LeaderSetupControl? SetupOrNull => Setup;

    private enum Phase : byte
    {
        None = 0,
        Look = 1,
        Settings = 2,
        Spheres = 3,
    }

    private Phase _phase;
    private int _fixedSpheres;

    private AbilityListSort _selectedSort;
    private AbilityListSort _availableSort;

    // AoWLeaderSetup.pas:862 runs the index from 0 to 6.
    private const int SelectedSphereButtonCount = 7;

    // AoWLeaderSetup.pas:877 keeps the low seven bits of the stored sphere.
    private const int SphereKindMask = 0b0111_1111;

    // LeaderSetupWinCreate sets it.
    public Leader Leader { get; set; } = null!;

    // AoWLeaderSetup.pas:1050
    public void Execute(LeaderSetupControl control)
    {
        Reset();
        Setup = control;
        _selectedSort = AbilityListSort.NameAscending;
        _availableSort = AbilityListSort.NameAscending;
        LeaderPanel.ImageLibraryTexture = UI.Graphics.TitleScreen;
        LeaderPanel.ImageLibraryIndexTexture = 4;
        RaceComboBox.Visible = Setup.Items.Count != 0 && Setup.Mode.Contains(LeaderSetupModes.Campaign);
        RaceLabel.Visible = RaceComboBox.Visible;
        if (RaceComboBox.Visible)
        {
            RaceComboBox.Items.Clear();
            for (int i = 0, last = Setup.Items.Count - 1; i <= last; i++)
            {
                int raceIndex = Setup.Items[i];
                string raceNames = UI.Engine.TranslateResourceString(GameTables.RaceNames[raceIndex]);
                _ = RaceComboBox.Items.AddObject(raceNames, item: IntToObject(raceIndex));
            }

            int indexOf = Setup.Items.IndexOf(RaceNumber.ToOriginal(Setup.OriginalLeader.Race));
            RaceComboBox.Selected = indexOf;
        }

        int race = RaceNumber.ToOriginal(Setup.OriginalLeader.Race);
        string raceNamesPlural = UI.Engine.TranslateResourceString(GameTables.RaceNamesPluralTexts[race]);
        SideNameLabel.Text = raceNamesPlural;
        LeftShield.CurrentImage = race + UIGraphics.RaceShieldPictureBase;
        RightShield.CurrentImage = race + UIGraphics.RaceShieldPictureBase;
        RightShield.Visible = !Setup.Mode.Contains(LeaderSetupModes.Campaign);
        LoadLeader();
        SaveLeader();
        if (Setup.Mode.Contains(LeaderSetupModes.Look))
        {
            SetPhase(Phase.Look);
        }
        else
        {
            if (Setup.Mode.Contains(LeaderSetupModes.Settings))
            {
                SetPhase(Phase.Settings);
            }
            else
            {
                if (Setup.Mode.Contains(LeaderSetupModes.Spheres))
                {
                    SetPhase(Phase.Spheres);
                }
            }
        }

        LeaderPanel.Visible = true;
    }

    // AoWLeaderSetup.pas:1083
    public void Finish()
    {
        SaveLeader();
        LeaderSetupControl control = Setup;
        control.Status = LeaderSetupControl.LeaderSetupStatus.Done;
        Setup = null;
        LeaderPanel.Visible = false;
        UI.SetupEvents.UpdatePlayerName(control.OriginalLeader.HeroName);
        _ = control.Done();
    }

    // AoWLeaderSetup.pas:1097
    public void Cancel()
    {
        SaveLeader();
        LeaderSetupControl control = Setup;
        control.Status = LeaderSetupControl.LeaderSetupStatus.Canceled;
        Setup = null;
        LeaderPanel.Visible = false;
        _ = control.Done();
    }

    // AoWLeaderSetup.pas:750
    public void LoadLeader() => Leader.Assign(Setup.OriginalLeader, UI.Engine);

    // AoWLeaderSetup.pas:755
    public void SaveLeader()
    {
        Setup.OriginalLeader.Assign(Leader, UI.Engine);
        Leader leader = Setup.OriginalLeader;
        LeaderNameLabel.Text = leader.HeroName;
        int inherentAttack = leader.InherentAttack;
        UnitAttackLabel.Text = inherentAttack.ToString(CultureInfo.InvariantCulture);
        int inherentDefense = leader.InherentDefense;
        UnitDefenseLabel.Text = inherentDefense.ToString(CultureInfo.InvariantCulture);
        int inherentDamage = leader.InherentDamage;
        UnitDamageLabel.Text = inherentDamage.ToString(CultureInfo.InvariantCulture);
        int inherentResistance = leader.InherentResistance;
        UnitResistanceLabel.Text = inherentResistance.ToString(CultureInfo.InvariantCulture);
        int hits = leader.Hits;
        UnitHitsLabel.Text = hits.ToString(CultureInfo.InvariantCulture);
        int moves = leader.Moves;
        UnitMovesLabel.Text = moves.ToString(CultureInfo.InvariantCulture);
        UnitAbilitiesList.Items.Clear();
        leader.ListAbilities(UnitAbilitiesList.Items);
        int race = RaceNumber.ToOriginal(leader.Race);
        string raceNamesPlural = UI.Engine.TranslateResourceString(GameTables.RaceNamesPluralTexts[race]);
        SideNameLabel.Text = raceNamesPlural;
        LeftShield.CurrentImage = race + UIGraphics.RaceShieldPictureBase;
        RightShield.CurrentImage = race + UIGraphics.RaceShieldPictureBase;
    }

    // AoWLeaderSetup.pas:775
    public void UpdateSkillPoints()
    {
        int skillPoints = Leader.GetSkillPoints();
        string skillPointsText = UI.Engine.TranslateResourceString(s_skillPointsText);
        int skillPointsMax = Leader.SkillPointsMax;
        SkillPointsLabel.Text = $"{skillPointsText} {skillPoints.ToString(CultureInfo.InvariantCulture)}/{skillPointsMax.ToString(CultureInfo.InvariantCulture)}";
    }

    // AoWLeaderSetup.pas:781
    public void UpdateStatistics()
    {
        HeroResource? resource = Leader.HeroResource;
        AttackBaseLabel.Text = resource.Attack.ToString(CultureInfo.InvariantCulture);
        DefenseBaseLabel.Text = resource.Defense.ToString(CultureInfo.InvariantCulture);
        DamageBaseLabel.Text = resource.Damage.ToString(CultureInfo.InvariantCulture);
        ResistanceBaseLabel.Text = resource.Resistance.ToString(CultureInfo.InvariantCulture);
        HitsBaseLabel.Text = resource.Hits.ToString(CultureInfo.InvariantCulture);
        MovesBaseLabel.Text = resource.Moves.ToString(CultureInfo.InvariantCulture);
        AttackAddedLabel.Text = Leader.UnitAttack.ToString(CultureInfo.InvariantCulture);
        DefenseAddedLabel.Text = Leader.UnitDefense.ToString(CultureInfo.InvariantCulture);
        DamageAddedLabel.Text = Leader.UnitDamage.ToString(CultureInfo.InvariantCulture);
        ResistanceAddedLabel.Text = Leader.UnitResistance.ToString(CultureInfo.InvariantCulture);
        HitsAddedLabel.Text = Leader.UnitHits.ToString(CultureInfo.InvariantCulture);
        MovesAddedLabel.Text = Leader.UnitMoves.ToString(CultureInfo.InvariantCulture);
        int inherentAttack = Leader.InherentAttack;
        AttackValueLabel.Text = inherentAttack.ToString(CultureInfo.InvariantCulture);
        int inherentDefense = Leader.InherentDefense;
        DefenseValueLabel.Text = inherentDefense.ToString(CultureInfo.InvariantCulture);
        int inherentDamage = Leader.InherentDamage;
        DamageValueLabel.Text = inherentDamage.ToString(CultureInfo.InvariantCulture);
        int inherentResistance = Leader.InherentResistance;
        ResistanceValueLabel.Text = inherentResistance.ToString(CultureInfo.InvariantCulture);
        int hits = Leader.Hits;
        HitsValueLabel.Text = hits.ToString(CultureInfo.InvariantCulture);
        int moves = Leader.Moves;
        MovesValueLabel.Text = moves.ToString(CultureInfo.InvariantCulture);
        UpdateSkillPoints();
    }

    // AoWLeaderSetup.pas:807
    public void UpdateLeader()
    {
        NameEdit.Text = Leader.HeroName;
        UpdateAbilities();
        UpdateStatistics();
    }

    // AoWLeaderSetup.pas:814
    public void SortSelectedAbilities()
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

    // AoWLeaderSetup.pas:830
    public void SortAvailableAbilities()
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

    // AoWLeaderSetup.pas:852
    public void UpdateAbilities()
    {
        AvailableAbilitiesList.Items.Clear();
        AvailableAbilitiesCostList.Items.Clear();
        foreach (CatalogSlot<Ability?> abilityRow in CatalogSequence.Forward(UI.Engine.GamePack.AbilityControl.Abilities))
        {
            int abilityIndex = abilityRow.Slot;
            GamePack gamePack = UI.Engine.GamePack;
            if (gamePack.AbilityControl.FindAbility(AbilityId.FromInt32(abilityIndex)) is not null && (gamePack.AbilityControl[AbilityId.FromInt32(abilityIndex)].SelectionTypes & (AbilitySelectionTypes.CustomizeLeader | AbilitySelectionTypes.HeroUpgrade)) != AbilitySelectionTypes.None)
            {
                if (gamePack.AbilityControl[AbilityId.FromInt32(abilityIndex)].CanExpand(Leader))
                {
                    string expandName = gamePack.AbilityControl[AbilityId.FromInt32(abilityIndex)].ExpandName(Leader);
                    _ = AvailableAbilitiesList.Items.AddObject(expandName, item: IntToObject(abilityIndex));
                    int expandCost = UI.Engine.GamePack.AbilityControl[AbilityId.FromInt32(abilityIndex)].ExpandCost(Leader);
                    _ = AvailableAbilitiesCostList.Items.Add(expandCost.ToString(CultureInfo.InvariantCulture));
                }
            }
        }

        SelectedAbilitiesList.Items.Clear();
        SelectedAbilitiesCostList.Items.Clear();
        AbilitySet resourceAbilities = Leader.HeroResource.Abilities.OwnAbilities;
        foreach (Ability ability in Leader.OwnAbilities)
        {
            if (resourceAbilities.Contains(ability) || (ability.SelectionTypes & (AbilitySelectionTypes.CustomizeLeader | AbilitySelectionTypes.HeroUpgrade)) != AbilitySelectionTypes.None)
            {
                string name = ability.GetName(Leader);
                string cost;
                if (resourceAbilities.Contains(ability) && ability.GetLevel(Leader.HeroResource.Abilities) == Leader.GetAbilityLevel(ability.AbilityId))
                {
                    name = $"{name} ({UI.Engine.TranslateResourceString(GameText.FixedText)})";
                    cost = "-";
                }
                else
                {
                    cost = (ability.GetSkillPoints(Leader) - ability.GetSkillPoints(Leader.HeroResource.Abilities)).ToString(CultureInfo.InvariantCulture);
                }

                _ = SelectedAbilitiesCostList.Items.Add(cost);
                _ = SelectedAbilitiesList.Items.AddObject(name, item: IntToObject(ability.AbilityId.Value));
            }
        }

        int count = AvailableAbilitiesList.Items.Count;
        AvailableAbilitiesScrollBar.Max = count - 1;
        int itemsCount = SelectedAbilitiesList.Items.Count;
        SelectedAbilitiesScrollBar.Max = itemsCount - 1;
        SortAvailableAbilities();
        SortSelectedAbilities();
    }

    // AoWLeaderSetup.pas:840
    public void SelectAvailableAbility(int index)
    {
        AvailableAbilitiesList.Selected = index;
        AvailableAbilitiesCostList.Selected = index;
    }

    // AoWLeaderSetup.pas:824
    public void SelectSelectedAbility(int index)
    {
        SelectedAbilitiesList.Selected = index;
        SelectedAbilitiesCostList.Selected = index;
    }

    // AoWLeaderSetup.pas:846
    public bool CanAddAbility(AbilityId abilityId)
    {
        GamePack gamePack = UI.Engine.GamePack;
        return gamePack.AbilityControl[abilityId].CanExpand(Leader) && gamePack.AbilityControl[abilityId].ExpandCost(Leader) <= Leader.GetSkillPoints();
    }

    // AoWLeaderSetup.pas:913
    private void SetPhase(Phase phase)
    {
        _phase = phase;
        Phase1Panel.Visible = phase == Phase.Look;
        Phase2Panel.Visible = phase == Phase.Settings;
        Phase3Panel.Visible = phase == Phase.Spheres;
        Phase1Header.Visible = phase == Phase.Look;
        Phase2Header.Visible = phase == Phase.Settings;
        Phase3Header.Visible = phase == Phase.Spheres;
        StatisticsPanel.Visible = phase > Phase.Settings;
        AbilityPanel.Visible = phase > Phase.Settings;
        LeaderNameLabel.Visible = phase > Phase.Look;
        LeaderLabel.Visible = !Setup.Mode.Contains(LeaderSetupModes.Campaign);
        SideNameLabel.Visible = !Setup.Mode.Contains(LeaderSetupModes.Campaign);
        LeftShield.Visible = !Setup.Mode.Contains(LeaderSetupModes.Campaign) || phase > Phase.Look;
        RightShield.Visible = !Setup.Mode.Contains(LeaderSetupModes.Campaign) || phase > Phase.Look;
        MainFaceFrame.Visible = !Setup.Mode.Contains(LeaderSetupModes.Campaign) || phase > Phase.Look;
        MainFace.Visible = MainFaceFrame.Visible;
        if (phase == Phase.Spheres || (phase == Phase.Settings && (Setup.Mode & LeaderSetupModes.Spheres) == LeaderSetupModes.None) || (phase == Phase.Look && (Setup.Mode & (LeaderSetupModes.Settings | LeaderSetupModes.Spheres)) == LeaderSetupModes.None))
        {
            string finish = UI.Engine.TranslateResourceString(s_finishText);
            NextButton.Text = finish;
        }
        else
        {
            string next = UI.Engine.TranslateResourceString(s_nextText);
            NextButton.Text = next;
        }

        switch (phase)
        {
            case Phase.Look:
                UpdateLeader();
                break;
            case Phase.Settings:
                UpdateLeader();
                break;
            case Phase.Spheres:
                UpdateSpheres();
                break;
            case Phase.None:
            default:
                break;
        }
    }

    // AoWLeaderSetup.pas:895
    public void SetFixedSpheres(int value)
    {
        _fixedSpheres = value;
        UpdateSpheres();
    }

    // AoWLeaderSetup.pas:901
    public void Reset()
    {
        ClearButton.Visible = true;
        DefaultButton.Visible = true;
        PreviousButton.Visible = true;
        NextButton.Visible = true;
        string step1CustomizeLeader = UI.Engine.TranslateResourceString(s_step1CustomizeLeaderText);
        Phase1Header.Text = step1CustomizeLeader;
        string step2AssignSkillPoints = UI.Engine.TranslateResourceString(s_step2AssignSkillPointsText);
        Phase2Header.Text = step2AssignSkillPoints;
        string step3AssignSpheres = UI.Engine.TranslateResourceString(s_step3AssignSpheresText);
        Phase3Header.Text = step3AssignSpheres;
        SetFixedSpheres(0);
    }

    // AoWLeaderSetup.pas:943
    public void UpdateSpheres()
    {
        for (int sphereIndex = 0; sphereIndex < SelectedSphereButtonCount; sphereIndex++)
        {
            // The loop runs over the seven buttons, so the last arm is the last button.
            Button button = sphereIndex switch
            {
                0 => SelectedSphere1Button,
                1 => SelectedSphere2Button,
                2 => SelectedSphere3Button,
                3 => SelectedSphere4Button,
                4 => SelectedSphere5Button,
                5 => SelectedSphere6Button,
                _ => SelectedSphere7Button,
            };
            if (sphereIndex < Leader.SphereCount)
            {
                button.Visible = true;
                switch ((int)Leader.GetSpheres(sphereIndex) & SphereKindMask)
                {
                    case (int)MagicSphere.Life:
                        ShowSphere(button, up: UIGraphics.LifeSphereButton);
                        break;
                    case (int)MagicSphere.Fire:
                        ShowSphere(button, up: UIGraphics.FireSphereButton);
                        break;
                    case (int)MagicSphere.Earth:
                        ShowSphere(button, up: UIGraphics.EarthSphereButton);
                        break;
                    case (int)MagicSphere.Air:
                        ShowSphere(button, up: UIGraphics.AirSphereButton);
                        break;
                    case (int)MagicSphere.Water:
                        ShowSphere(button, up: UIGraphics.WaterSphereButton);
                        break;
                    case (int)MagicSphere.Death:
                        ShowSphere(button, up: UIGraphics.DeathSphereButton);
                        break;
                    default:
                        break;
                }
            }
            else
            {
                button.Visible = false;
            }

            if (sphereIndex < _fixedSpheres)
            {
                button.CaptureInput = false;
                button.ImageLibraryIndexUp++;
            }
            else
            {
                button.CaptureInput = true;
            }
        }

        int sphereCount = Leader.SphereCount;
        string selectedSpheres = UI.Engine.TranslateResourceString(s_selectedSpheresText);
        SelectedSpheresLabel.Text = $"{selectedSpheres} ({sphereCount.ToString(CultureInfo.InvariantCulture)}/{Leader.SpherePicksMax.ToString(CultureInfo.InvariantCulture)})";
        if (Leader.CanAddSphere(MagicSphere.Life))
        {
            SelectLifeButton.ImageLibraryIndexUp = UIGraphics.LifeSphereButton;
            SelectLifeButton.CaptureInput = true;
        }
        else
        {
            SelectLifeButton.ImageLibraryIndexUp = UIGraphics.LifeSphereButton + 1;
            SelectLifeButton.CaptureInput = false;
        }

        if (Leader.CanAddSphere(MagicSphere.Death))
        {
            SelectDeathButton.ImageLibraryIndexUp = UIGraphics.DeathSphereButton;
            SelectDeathButton.CaptureInput = true;
        }
        else
        {
            SelectDeathButton.ImageLibraryIndexUp = UIGraphics.DeathSphereButton + 1;
            SelectDeathButton.CaptureInput = false;
        }

        if (Leader.CanAddSphere(MagicSphere.Fire))
        {
            SelectFireButton.ImageLibraryIndexUp = UIGraphics.FireSphereButton;
            SelectFireButton.CaptureInput = true;
        }
        else
        {
            SelectFireButton.ImageLibraryIndexUp = UIGraphics.FireSphereButton + 1;
            SelectFireButton.CaptureInput = false;
        }

        if (Leader.CanAddSphere(MagicSphere.Water))
        {
            SelectWaterButton.ImageLibraryIndexUp = UIGraphics.WaterSphereButton;
            SelectWaterButton.CaptureInput = true;
        }
        else
        {
            SelectWaterButton.ImageLibraryIndexUp = UIGraphics.WaterSphereButton + 1;
            SelectWaterButton.CaptureInput = false;
        }

        if (Leader.CanAddSphere(MagicSphere.Earth))
        {
            SelectEarthButton.ImageLibraryIndexUp = UIGraphics.EarthSphereButton;
            SelectEarthButton.CaptureInput = true;
        }
        else
        {
            SelectEarthButton.ImageLibraryIndexUp = UIGraphics.EarthSphereButton + 1;
            SelectEarthButton.CaptureInput = false;
        }

        if (Leader.CanAddSphere(MagicSphere.Air))
        {
            SelectAirButton.ImageLibraryIndexUp = UIGraphics.AirSphereButton;
            SelectAirButton.CaptureInput = true;
        }
        else
        {
            SelectAirButton.ImageLibraryIndexUp = UIGraphics.AirSphereButton + 1;
            SelectAirButton.CaptureInput = false;
        }

        SelectLifeButton.IsDrawn = false;
        SelectDeathButton.IsDrawn = false;
        SelectFireButton.IsDrawn = false;
        SelectWaterButton.IsDrawn = false;
        SelectEarthButton.IsDrawn = false;
        SelectAirButton.IsDrawn = false;

        // The down cell is the next index. A sphere the leader cannot add shows that cell.
        static void ShowSphere(Button button, int up)
        {
            button.ImageLibraryIndexDown = up + 1;
            button.ImageLibraryIndexLit = up + UIGraphics.SphereButtonLitOffset;
            button.ImageLibraryIndexUp = up;
        }
    }

    // AoWLeaderSetup.pas:269
    public void LeaderSetupWinCreate() => Leader = new Leader(null) { Holder = UI.Engine };

    // AoWLeaderSetup.pas:274
    // A session without create events never made the leader.
    public void LeaderSetupWinDestroy() => Leader?.Dispose();

    // AoWLeaderSetup.pas:279
    public void AddAbilityClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (AvailableAbilitiesList.Selected != -1)
        {
            int abilityId = ObjectToInt(AvailableAbilitiesList.Items.Objects[AvailableAbilitiesList.Selected]);
            if (CanAddAbility(AbilityId.FromInt32(abilityId)))
            {
                _ = Leader.ExpandAbility(AbilityId.FromInt32(abilityId));
                UpdateAbilities();
                UpdateLeader();
            }
        }
    }

    // AoWLeaderSetup.pas:296
    public void RemoveAbilityClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (SelectedAbilitiesList.Selected != -1)
        {
            int abilityId = ObjectToInt(SelectedAbilitiesList.Items.Objects[SelectedAbilitiesList.Selected]);
            if (Leader.HeroResource.Abilities.HasOwnAbility(AbilityId.FromInt32(abilityId)) && Leader.HeroResource.Abilities.GetOwnAbilityLevel(AbilityId.FromInt32(abilityId)) == Leader.GetAbilityLevel(AbilityId.FromInt32(abilityId)))
            {
                return;
            }

            _ = Leader.RemoveAbility(AbilityId.FromInt32(abilityId));
            UpdateAbilities();
            UpdateLeader();
        }
    }

    // AoWLeaderSetup.pas:312
    public void DrawSelectionFace(Frame sender, LockedSurface lockedSurface, int offset)
    {
        LeaderSetupControl setup = Setup;
        int index = Leader.FaceIndex;
        while (offset < 0)
        {
            offset += 1;
            index = UI.Engine.GamePack.FaceResources.PreviousFace(index);
        }

        while (offset > 0)
        {
            offset -= 1;
            index = UI.Engine.GamePack.FaceResources.NextFace(index);
        }

        Frame image = sender;
        Rect faceRectangle = new(Phase1Panel.AbsoluteLeft + image.WinLeft + 2, Phase1Panel.AbsoluteTop + image.WinTop, Phase1Panel.AbsoluteLeft + image.WinLeft + image.WinWidth - 2, Phase1Panel.AbsoluteTop + image.WinTop + image.WinHeight - 2);

        if (setup.OriginalLeader.GetFace() is not null)
        {
            // The index is a face of the list.
            FaceResource face = UI.Engine.GamePack.FaceResources.ItemOrNull<FaceResource>(index)!;
            face.FaceImage?.ShowStretched(faceRectangle, lockedSurface);
        }
    }

    // AoWLeaderSetup.pas:345
    public void FacePrevBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        int previousFace = UI.Engine.GamePack.FaceResources.PreviousFace(Leader.FaceIndex);
        Leader.FaceIndex = previousFace;
        UI.TitleWindow.MainWindow.IsDrawn = false;
    }

    // AoWLeaderSetup.pas:352
    public void FaceNextBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        int nextFace = UI.Engine.GamePack.FaceResources.NextFace(Leader.FaceIndex);
        Leader.FaceIndex = nextFace;
        UI.TitleWindow.MainWindow.IsDrawn = false;
    }

    // AoWLeaderSetup.pas:359
    public void PrevBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        switch (_phase)
        {
            case Phase.Look:
                if (Setup.Mode.Contains(LeaderSetupModes.Campaign))
                {
                    Cancel();
                }

                break;
            case Phase.Settings:
                SaveLeader();
                if (Setup.Mode.Contains(LeaderSetupModes.Look))
                {
                    SetPhase(Phase.Look);
                }

                break;
            case Phase.Spheres:
                SaveLeader();
                if (Setup.Mode.Contains(LeaderSetupModes.Settings))
                {
                    SetPhase(Phase.Settings);
                }
                else
                {
                    if (Setup.Mode.Contains(LeaderSetupModes.Look))
                    {
                        SetPhase(Phase.Look);
                    }
                }

                break;
            case Phase.None:
            default:
                break;
        }
    }

    // AoWLeaderSetup.pas:376
    public void NextBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        switch (_phase)
        {
            case Phase.Look:
                SaveLeader();
                if (Setup.Mode.Contains(LeaderSetupModes.Settings))
                {
                    SetPhase(Phase.Settings);
                }
                else
                {
                    if (Setup.Mode.Contains(LeaderSetupModes.Spheres))
                    {
                        SetPhase(Phase.Spheres);
                    }
                    else
                    {
                        Finish();
                    }
                }

                UI.TitleWindow.MainWindow.IsDrawn = false;
                break;
            case Phase.Settings:
                SaveLeader();
                if (Setup.Mode.Contains(LeaderSetupModes.Spheres))
                {
                    SetPhase(Phase.Spheres);
                }
                else
                {
                    Finish();
                }

                UI.TitleWindow.MainWindow.IsDrawn = false;
                break;
            case Phase.Spheres:
                if (Leader.SphereCount == Leader.SpherePicksMax)
                {
                    Finish();
                }
                else
                {
                    MessageDialog.ResetMessageDialog(UI.MessageDialog);
                    _ = UI.MessageDialog.MessageMemo.Items.Add("");
                    string pleaseAssignAllSpheres = UI.Engine.TranslateResourceString(s_pleaseAssignAllSpheresText);
                    _ = UI.MessageDialog.MessageMemo.Items.Add(pleaseAssignAllSpheres);
                    UI.MessageDialog.OKPanel.Visible = true;
                    UI.MessageDialog.Window.Visible = true;
                }

                break;
            case Phase.None:
            default:
                break;
        }
    }

    // AoWLeaderSetup.pas:405
    public void MainFaceFrPreDraw(Frame sender, LockedSurface lockedSurface)
    {
        LeaderSetupControl setup = Setup;
        if (_phase > Phase.Look)
        {
            Frame frame = sender;
            Rect faceRectangle = new(LeaderMainPanel.AbsoluteLeft + frame.WinLeft + 2, LeaderMainPanel.AbsoluteTop + frame.WinTop, LeaderMainPanel.AbsoluteLeft + frame.WinLeft + frame.WinWidth - 2, LeaderMainPanel.AbsoluteTop + frame.WinTop + frame.WinHeight - 2);

            setup.OriginalLeader.GetFace()?.ShowStretched(faceRectangle, lockedSurface);
        }
    }

    // AoWLeaderSetup.pas:422
    public void NameEditChange() => Leader.HeroName = NameEdit.Text;

    // AoWLeaderSetup.pas:427
    public void SelectedAbilitiesCostChange() => SelectSelectedAbility(SelectedAbilitiesCostList.Selected);

    // AoWLeaderSetup.pas:432
    public void SelectedAbilitiesChange() => SelectSelectedAbility(SelectedAbilitiesList.Selected);

    // AoWLeaderSetup.pas:437
    public void AvailableAbilitiesCostChange() => SelectAvailableAbility(AvailableAbilitiesCostList.Selected);

    // AoWLeaderSetup.pas:442
    public void AvailableAbilitiesChange() => SelectAvailableAbility(AvailableAbilitiesList.Selected);

    // AoWLeaderSetup.pas:447
    public void SelectedAbilitiesLBChange()
    {
        SelectedAbilitiesList.ListOffset = SelectedAbilitiesScrollBar.Position;
        SelectedAbilitiesCostList.ListOffset = SelectedAbilitiesScrollBar.Position;
    }

    // AoWLeaderSetup.pas:453
    public void AvailableAbilitiesLBChange()
    {
        AvailableAbilitiesList.ListOffset = AvailableAbilitiesScrollBar.Position;
        AvailableAbilitiesCostList.ListOffset = AvailableAbilitiesScrollBar.Position;
    }

    // AoWLeaderSetup.pas:459
    public void AttUpClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        Leader.SetUnitAttack((Leader.UnitAttack + 1).TruncateToSByte());
        UpdateStatistics();
    }

    // AoWLeaderSetup.pas:466
    public void AttDnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        Leader.SetUnitAttack((Leader.UnitAttack - 1).TruncateToSByte());
        UpdateStatistics();
    }

    // AoWLeaderSetup.pas:473
    public void DefUpClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        Leader.SetUnitDefense((Leader.UnitDefense + 1).TruncateToSByte());
        UpdateStatistics();
    }

    // AoWLeaderSetup.pas:480
    public void DefDnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        Leader.SetUnitDefense((Leader.UnitDefense - 1).TruncateToSByte());
        UpdateStatistics();
    }

    // AoWLeaderSetup.pas:487
    public void DamUpClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        Leader.SetUnitDamage((Leader.UnitDamage + 1).TruncateToSByte());
        UpdateStatistics();
    }

    // AoWLeaderSetup.pas:494
    public void DamDnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        Leader.SetUnitDamage((Leader.UnitDamage - 1).TruncateToSByte());
        UpdateStatistics();
    }

    // AoWLeaderSetup.pas:501
    public void ResUpClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        Leader.SetUnitResistance((Leader.UnitResistance + 1).TruncateToSByte());
        UpdateStatistics();
    }

    // AoWLeaderSetup.pas:508
    public void ResDnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        Leader.SetUnitResistance((Leader.UnitResistance - 1).TruncateToSByte());
        UpdateStatistics();
    }

    // AoWLeaderSetup.pas:515
    public void HitUpClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        Leader.SetUnitHits((Leader.UnitHits + 1).TruncateToSByte());
        UpdateStatistics();
    }

    // AoWLeaderSetup.pas:522
    public void HitDnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        Leader.SetUnitHits((Leader.UnitHits - 1).TruncateToSByte());
        UpdateStatistics();
    }

    // AoWLeaderSetup.pas:529
    public void MovUpClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        Leader.SetUnitMoves((Leader.UnitMoves + 1).TruncateToSByte());
        UpdateStatistics();
    }

    // AoWLeaderSetup.pas:536
    public void MovDnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        Leader.SetUnitMoves((Leader.UnitMoves - 1).TruncateToSByte());
        UpdateStatistics();
    }

    // AoWLeaderSetup.pas:543
    public void ClearBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        switch (_phase)
        {
            case Phase.Look:
                {
                    Leader leader = Leader;
                    leader.Nickname = "";
                    leader.HeroName = "";
                    UpdateLeader();
                }

                break;
            case Phase.Settings:
                {
                    Leader leader = Leader;
                    leader.AssignAbility(leader.HeroResource.Abilities);
                    leader.SetUnitAttack(0);
                    leader.SetUnitDefense(0);
                    leader.SetUnitDamage(0);
                    leader.SetUnitHits(0);
                    leader.SetUnitMoves(0);
                    leader.SetUnitResistance(0);
                    UpdateLeader();
                }

                break;
            case Phase.Spheres:
                Leader.ClearSpheres();
                UpdateSpheres();
                break;
            case Phase.None:
            default:
                break;
        }
    }

    // AoWLeaderSetup.pas:568
    public void DefaultBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        UI.TitleWindow.MainWindow.IsDrawn = false;
        switch (_phase)
        {
            case Phase.Look:
                {
                    Leader leader = Leader;
                    leader.Nickname = Setup.Leader.Nickname;
                    leader.HeroName = Setup.Leader.HeroName;
                    leader.FaceIndex = Setup.Leader.FaceIndex;
                    UpdateLeader();
                }

                break;
            case Phase.Settings:
                {
                    Leader leader = Leader;
                    leader.AssignAbility(Setup.Leader);
                    leader.SetUnitAttack(Setup.Leader.UnitAttack);
                    leader.SetUnitDefense(Setup.Leader.UnitDefense);
                    leader.SetUnitDamage(Setup.Leader.UnitDamage);
                    leader.SetUnitHits(Setup.Leader.UnitHits);
                    leader.SetUnitMoves(Setup.Leader.UnitMoves);
                    leader.SetUnitResistance(Setup.Leader.UnitResistance);
                    UpdateLeader();
                }

                break;
            case Phase.Spheres:
                {
                    Leader leader = Leader;
                    leader.ClearSpheres();
                    for (int i = 0, last = Setup.Leader.SphereCount - 1; i <= last; i++)
                    {
                        _ = leader.AddSphere(Setup.Leader.GetSpheres(i));
                    }

                    UpdateLeader();
                    UpdateSpheres();
                }

                break;
            case Phase.None:
            default:
                break;
        }
    }

    // AoWLeaderSetup.pas:604
    public void SelLifeClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (Leader.CanAddSphere(MagicSphere.Life))
        {
            _ = Leader.AddSphere(MagicSphere.Life);
            UpdateSpheres();
        }
    }

    // AoWLeaderSetup.pas:614
    public void SelFireClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (Leader.CanAddSphere(MagicSphere.Fire))
        {
            _ = Leader.AddSphere(MagicSphere.Fire);
            UpdateSpheres();
        }
    }

    // AoWLeaderSetup.pas:624
    public void SelDeathClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (Leader.CanAddSphere(MagicSphere.Death))
        {
            _ = Leader.AddSphere(MagicSphere.Death);
            UpdateSpheres();
        }
    }

    // AoWLeaderSetup.pas:634
    public void SelWaterClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (Leader.CanAddSphere(MagicSphere.Water))
        {
            _ = Leader.AddSphere(MagicSphere.Water);
            UpdateSpheres();
        }
    }

    // AoWLeaderSetup.pas:644
    public void SelAirClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (Leader.CanAddSphere(MagicSphere.Air))
        {
            _ = Leader.AddSphere(MagicSphere.Air);
            UpdateSpheres();
        }
    }

    // AoWLeaderSetup.pas:654
    public void SelEarthClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (Leader.CanAddSphere(MagicSphere.Earth))
        {
            _ = Leader.AddSphere(MagicSphere.Earth);
            UpdateSpheres();
        }
    }

    // AoWLeaderSetup.pas:664
    public void DeleteSphereClick(int slot)
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        int sphereCount = Leader.SphereCount;
        if (slot < sphereCount)
        {
            _ = Leader.DeleteSphereIndex(slot);
        }

        UpdateSpheres();
    }

    // AoWLeaderSetup.pas:672
    public void RaceCBChange()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        object? objectValue = RaceComboBox.Items.Objects[RaceComboBox.Selected];
        Leader.SetRace(ObjectToInt(objectValue).TruncateToSByte());
    }

    // AoWLeaderSetup.pas:678
    public void SelectedAbilitiesSortClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        _selectedSort = _selectedSort == AbilityListSort.NameAscending ? AbilityListSort.NameDescending : AbilityListSort.NameAscending;

        SortSelectedAbilities();
    }

    // AoWLeaderSetup.pas:686
    public void SelectedAbilitiesCostSortClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        _selectedSort = _selectedSort == AbilityListSort.CostAscending ? AbilityListSort.CostDescending : AbilityListSort.CostAscending;

        SortSelectedAbilities();
    }

    // AoWLeaderSetup.pas:694
    public void AvailableAbilitiesSortClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        _availableSort = _availableSort == AbilityListSort.NameAscending ? AbilityListSort.NameDescending : AbilityListSort.NameAscending;

        SortAvailableAbilities();
    }

    // AoWLeaderSetup.pas:702
    public void AvailableAbilitiesCostSortClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        _availableSort = _availableSort == AbilityListSort.CostAscending ? AbilityListSort.CostDescending : AbilityListSort.CostAscending;

        SortAvailableAbilities();
    }

    // AoWLeaderSetup.pas:710
    public void SBaseClick() => UI.General.PlayButtonSound(ButtonSound.Click);

    // AoWLeaderSetup.pas:715
    public void SExtraClick() => UI.General.PlayButtonSound(ButtonSound.Click);

    // AoWLeaderSetup.pas:720
    public void SFinalClick() => UI.General.PlayButtonSound(ButtonSound.Click);

    // AoWLeaderSetup.pas:725
    public void SelectedAbilitiesCostMouseDown(MouseButton button, ShiftStates shift, int x, int y)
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

    // AoWLeaderSetup.pas:737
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

    private static readonly string s_finishText = "Finish";
    private static readonly string s_nextText = "Next";
    private static readonly string s_pleaseAssignAllSpheresText = "Please assign all spheres!";
    private static readonly string s_selectedSpheresText = "Selected Spheres";
    private static readonly string s_skillPointsText = "Skill Points";
    private static readonly string s_step1CustomizeLeaderText = "Step 1: Customize Leader";
    private static readonly string s_step2AssignSkillPointsText = "Step 2: Assign Skill Points";
    private static readonly string s_step3AssignSpheresText = "Step 3: Assign Spheres";
}
