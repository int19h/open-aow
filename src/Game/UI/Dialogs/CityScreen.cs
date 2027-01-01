// Translated from AoWCityScreen.pas.
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Aow.Engine.Nodes;
using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Game.Units;
using Aow.Game.World;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;
using Aow.Graphics;
using Aow.Rtl;
using Aow.Rtl.Host;
using static Aow.Rtl.DelphiTextCompare;
using static Aow.Rtl.IntegerObjects;

namespace Aow.Game.UI.Dialogs;

// city, preview, view, action, production, queue, mode, migrations, sort, images
public sealed partial class CityScreen(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Window Window { get; private set; } = null!;
    public Panel UnitPanel { get; private set; } = null!;
    public ListBox UnitAbilitiesList { get; private set; } = null!;
    public Image UnitMovesIcon { get; private set; } = null!;
    public Label UnitAttackLabel { get; private set; } = null!;
    public Label UnitDefenseLabel { get; private set; } = null!;
    public Label UnitMovesLabel { get; private set; } = null!;
    public Label UnitDamageLabel { get; private set; } = null!;
    public Label UnitResistanceLabel { get; private set; } = null!;
    public Label UnitHitsLabel { get; private set; } = null!;
    public Label UnitAlignmentLabel { get; private set; } = null!;
    public Label UnitLevelLabel { get; private set; } = null!;
    public Label StructureNameLabel { get; private set; } = null!;
    public Label UnitCostLabel { get; private set; } = null!;
    public Label UnitLabel { get; private set; } = null!;
    public Label UnitTurnsLabel { get; private set; } = null!;
    public CheckBox Production1CheckBox { get; private set; } = null!;
    public CheckBox Production2CheckBox { get; private set; } = null!;
    public CheckBox Production3CheckBox { get; private set; } = null!;
    public CheckBox Production4CheckBox { get; private set; } = null!;
    public CheckBox Production5CheckBox { get; private set; } = null!;
    public CheckBox Production6CheckBox { get; private set; } = null!;
    public CheckBox Production7CheckBox { get; private set; } = null!;
    public CheckBox Production8CheckBox { get; private set; } = null!;
    public CheckBox Production9CheckBox { get; private set; } = null!;
    public CheckBox Production10CheckBox { get; private set; } = null!;
    public CheckBox Production11CheckBox { get; private set; } = null!;
    public CheckBox Production12CheckBox { get; private set; } = null!;
    public CheckBox Action4CheckBox { get; private set; } = null!;
    public CheckBox Action5CheckBox { get; private set; } = null!;
    public CheckBox Action6CheckBox { get; private set; } = null!;
    public CheckBox Action1CheckBox { get; private set; } = null!;
    public CheckBox Action2CheckBox { get; private set; } = null!;
    public CheckBox Action3CheckBox { get; private set; } = null!;
    public Panel UpgradePanel { get; private set; } = null!;
    public Label UpgradeLabel { get; private set; } = null!;
    public Memo UpgradeMemo { get; private set; } = null!;
    public Image Oval { get; private set; } = null!;
    public Image LeftShadow { get; private set; } = null!;
    public Image RightShadow { get; private set; } = null!;
    public Button CityButton3 { get; private set; } = null!;
    public Button CityButton1 { get; private set; } = null!;
    public ListBox QueueList { get; private set; } = null!;
    public Panel ActivityPanel { get; private set; } = null!;
    public Panel InfoPanel2 { get; private set; } = null!;
    public Label ActiveActionLabel { get; private set; } = null!;
    public Label ActiveActionTurnsLabel { get; private set; } = null!;
    public Panel ActivityPanel2 { get; private set; } = null!;
    public Gauge ActiveActionTurnsBar { get; private set; } = null!;
    public Button CityButton2 { get; private set; } = null!;
    public Panel InfoPanel { get; private set; } = null!;
    public Panel PopulationPanel { get; private set; } = null!;
    public Memo PopulationMemo { get; private set; } = null!;
    public Memo PopulationHeader { get; private set; } = null!;
    public Memo IncomeMemo { get; private set; } = null!;
    public Memo IncomeHeader { get; private set; } = null!;
    public Memo EnhancementsMemo { get; private set; } = null!;
    public Memo EnhancementsHeader { get; private set; } = null!;
    public Frame RightPillar { get; private set; } = null!;
    public Frame LeftPillar { get; private set; } = null!;
    public Label QueueLabel { get; private set; } = null!;
    public CheckBox LoopQueueCheckBox { get; private set; } = null!;
    public Label RepeatLabel { get; private set; } = null!;
    public Panel ActiveActionPanel { get; private set; } = null!;
    public Image CurrentActionImage { get; private set; } = null!;
    public Panel UnitPictureFramePanel { get; private set; } = null!;
    public Image UpgradePicture { get; private set; } = null!;
    public Label UpgradeCostLabel { get; private set; } = null!;
    public Label UpgradeTurnsLabel { get; private set; } = null!;
    public Panel MigratePanel { get; private set; } = null!;
    public Label MigrateTurnsLabel { get; private set; } = null!;
    public ListBox<MigrationItem> MigrationRaceList { get; private set; } = null!;
    public ListBox MigrationRelationList { get; private set; } = null!;
    public ListBox MigrationTurnsList { get; private set; } = null!;
    public VerticalScrollBar MigrationScrollBar { get; private set; } = null!;
    public Label CurrentRaceLabel { get; private set; } = null!;
    public Label CurrentRelationLabel { get; private set; } = null!;
    public Label UpgradeInfoLabel { get; private set; } = null!;
    public Memo IncomeGoldMemo { get; private set; } = null!;
    public Label MigrateInfoLabel { get; private set; } = null!;
    public UserDrawBox MapView { get; private set; } = null!;
    public Button NextCityButton { get; private set; } = null!;
    public Button PreviousCityButton { get; private set; } = null!;

    // The city that the open screen shows. ShowCity sets it and the hide clears it.
    [AllowNull]
    private City City { get; set; }

    private City? CityOrNull => City;

    // A city without an order makes goods, so its picture is the one of this order.
    private static readonly Trade s_merchandise = new(0);

    private CombatMap? _preview;
    private int _viewX;
    private int _viewY;
    private CityAction _action;
    private int _productionIndex;
    private int _queueIndex;

    private enum CityPage : byte
    {
        Info = 0,
        Activity = 1,
        Queue = 2,
    }

    private enum MigrationColumnSort : byte
    {
        TurnsAscending = 0,
        TurnsDescending = 1,
        RaceAscending = 2,
        RaceDescending = 3,
        RelationAscending = 4,
        RelationDescending = 5,
    }

    private CityPage _mode;
    private MigrationList? _migrations;
    private MigrationColumnSort _migrationSort;
    private int? _heldMigrationRace;

    // AoWCityScreen.pas:748
    public void FreePreview()
    {
        if (_preview is not null)
        {
            try
            {
                _preview.Dispose();
            }
            finally
            {
                _preview = null;
            }
        }
    }

    // AoWCityScreen.pas:775
    public void ResetChecks()
    {
        Production1CheckBox.Checked = false;
        Production2CheckBox.Checked = false;
        Production3CheckBox.Checked = false;
        Production4CheckBox.Checked = false;
        Production5CheckBox.Checked = false;
        Production6CheckBox.Checked = false;
        Production7CheckBox.Checked = false;
        Production8CheckBox.Checked = false;
        Production9CheckBox.Checked = false;
        Production10CheckBox.Checked = false;
        Production11CheckBox.Checked = false;
        Production12CheckBox.Checked = false;
        Action1CheckBox.Checked = false;
        Action2CheckBox.Checked = false;
        Action3CheckBox.Checked = false;
        Action4CheckBox.Checked = false;
        Action5CheckBox.Checked = false;
        Action6CheckBox.Checked = false;
    }

    // AoWCityScreen.pas:797
    public void Reset()
    {
        _mode = CityPage.Info;
        InfoPanel.Visible = true;
        InfoPanel2.Visible = true;
        ActivityPanel.Visible = false;
        ActivityPanel2.Visible = false;
        UnitPanel.Visible = false;
        UpgradePanel.Visible = false;
        MigratePanel.Visible = false;
        CityButton1.Visible = true;
        string options = UI.Engine.TranslateResourceString(GameText.OptionsText);
        CityButton1.Text = options;
        CityButton2.Visible = false;
        PreviousCityButton.Visible = !CityButton2.Visible;
        NextCityButton.Visible = !CityButton2.Visible;
        LeftShadow.Visible = UI.Engine.AnimationDetail != 0;
        RightShadow.Visible = UI.Engine.AnimationDetail != 0;
        Oval.Visible = UI.Engine.AnimationDetail != 0;
        _migrationSort = MigrationColumnSort.TurnsAscending;
        _heldMigrationRace = null;
        _productionIndex = 0;
        QueueList.Selected = -1;
        FreePreview();
        string queue = UI.Engine.TranslateResourceString(GameText.QueueText);
        QueueLabel.Text = queue;
        string repeat = UI.Engine.TranslateResourceString(GameText.RepeatText);
        RepeatLabel.Text = repeat;
        if (_migrations is not null)
        {
            try
            {
                _migrations.Dispose();
            }
            finally
            {
                _migrations = null;
            }
        }
    }

    // AoWCityScreen.pas:829
    public void CloseCity()
    {
        Reset();
        City = null;
        UI.General.Manager.OverlayPriority = 0;
    }

    // AoWCityScreen.pas:836
    private void SetMode(CityPage mode)
    {
        _mode = mode;
        switch (_mode)
        {
            case CityPage.Info:
                InfoPanel.Visible = true;
                InfoPanel2.Visible = true;
                ActivityPanel.Visible = false;
                ActivityPanel2.Visible = false;
                string change = UI.Engine.TranslateResourceString(GameText.ChangeText);
                CityButton1.Text = change;
                CityButton1.Visible = true;
                CityButton2.Visible = false;
                PreviousCityButton.Visible = !CityButton2.Visible;
                NextCityButton.Visible = !CityButton2.Visible;
                string exit = UI.Engine.TranslateResourceString(LayerText.ExitText);
                CityButton3.Text = exit;
                QueueList.Selected = -1;
                LeftPillar.Visible = HasPillars;
                RightPillar.Visible = HasPillars;
                EndPictureAbove(InfoPanel);
                break;
            case CityPage.Activity:
                QueueList.Selected = -1;
                InfoPanel.Visible = false;
                InfoPanel2.Visible = false;
                ActivityPanel.Visible = true;
                ActivityPanel2.Visible = true;
                string info = UI.Engine.TranslateResourceString(GameText.InfoText);
                CityButton1.Text = info;
                string done = UI.Engine.TranslateResourceString(GameText.DoneText);
                CityButton3.Text = done;
                LeftPillar.Visible = false;
                RightPillar.Visible = false;
                EndPictureAbove(ActivityPanel);
                MigrationRaceList.CaptureInput = true;
                MigrationTurnsList.CaptureInput = true;
                MigrationRelationList.CaptureInput = true;
                break;
            case CityPage.Queue:
                ResetChecks();
                QueueList.Selected = -1;
                InfoPanel.Visible = false;
                InfoPanel2.Visible = false;
                ActivityPanel.Visible = true;
                ActivityPanel2.Visible = true;
                LeftPillar.Visible = false;
                RightPillar.Visible = false;
                string infoText = UI.Engine.TranslateResourceString(GameText.InfoText);
                CityButton1.Text = infoText;
                string doneText = UI.Engine.TranslateResourceString(GameText.DoneText);
                CityButton3.Text = doneText;
                MigrationRaceList.CaptureInput = false;
                MigrationTurnsList.CaptureInput = false;
                MigrationRelationList.CaptureInput = false;
                MigrationRaceList.Selected = -1;
                MigrationTurnsList.Selected = -1;
                MigrationRelationList.Selected = -1;
                _heldMigrationRace = null;
                break;
            default:
                break;
        }
    }

    // AoWCityScreen.pas:892
    public void SortMigration()
    {
        OrderMigration();
        KeepHeldMigration(intoView: true);
    }

    private void OrderMigration()
    {
        switch (_migrationSort)
        {
            case MigrationColumnSort.TurnsAscending:
                MigrationTurnsList.Items.SortStringsNumericalAscending(linkedStrings: [MigrationRaceList.Items, MigrationRelationList.Items]);
                break;
            case MigrationColumnSort.TurnsDescending:
                MigrationTurnsList.Items.SortStringsNumericalDescending(linkedStrings: [MigrationRaceList.Items, MigrationRelationList.Items]);
                break;
            case MigrationColumnSort.RaceAscending:
                MigrationRaceList.Items.SortStringsAscending(linkedStrings: [MigrationTurnsList.Items, MigrationRelationList.Items]);
                break;
            case MigrationColumnSort.RaceDescending:
                MigrationRaceList.Items.SortStringsDescending(linkedStrings: [MigrationTurnsList.Items, MigrationRelationList.Items]);
                break;
            case MigrationColumnSort.RelationAscending:
                MigrationRelationList.Items.SortStringsAscending(linkedStrings: [MigrationTurnsList.Items, MigrationRaceList.Items]);
                break;
            case MigrationColumnSort.RelationDescending:
                MigrationRelationList.Items.SortStringsDescending(linkedStrings: [MigrationTurnsList.Items, MigrationRaceList.Items]);
                break;
            default:
                break;
        }
    }

    // The race stays with the row across a sort and a rebuild (deviations.md section 160).
    private void KeepHeldMigration(bool intoView)
    {
        if (GateSwitches.EmulateOriginalBugs || _heldMigrationRace is null)
        {
            return;
        }

        int index = HeldRow.IndexOf(MigrationRaceList.Items, holds: item => item is MigrationItem migration && migration.Race == _heldMigrationRace);
        SelectMigration(index);
        HeldRow.Show(index, bar: MigrationScrollBar, list: MigrationRaceList, intoView: intoView, linked: [MigrationTurnsList, MigrationRelationList]);
    }

    // AoWCityScreen.pas:919
    public void SelectDefaultAction()
    {
        ResetChecks();
        Action1CheckBox.Checked = true;
        SelectAction(CityAction.Trade);
    }

    // AoWCityScreen.pas:926
    public void SelectProduction(int index)
    {
        UnitProduction? unitProduction = City.Production.UnitProductions.GetItemOrNull(index);
        if (unitProduction is not null)
        {
            _productionIndex = index;
            if (unitProduction.Researched)
            {
                SelectAction(CityAction.Produce);
                UI.Engine.StrategicMap.TutorialControl.ShowMessage(58, immediate: true, onceOnly: true);
            }
            else
            {
                SelectAction(CityAction.Research);
            }
        }
    }

    // AoWCityScreen.pas:943
    public void SelectMigration(int index)
    {
        if (index >= 0 && index < MigrationRaceList.Items.Count)
        {
            // Every row of the list holds its race.
            MigrationItem migration = MigrationRaceList.Items.Objects[index]!;
            MigrationRaceList.Selected = index;
            MigrationTurnsList.Selected = index;
            MigrationRelationList.Selected = index;
            MigrateTurnsLabel.Text = migration.Time.ToString(CultureInfo.InvariantCulture);
            string raceNames = UI.Engine.TranslateResourceString(GameTables.RaceNames[City.Race]);
            string format = AbilityRules.Format(UI.Engine.TranslateResourceString(s_relationMinusFormat), arguments: [raceNames, -15]);
            MigrateInfoLabel.Text = format;
            MigrateInfoLabel.Text = $"{MigrateInfoLabel.Text}   ";
            string raceNamesText = UI.Engine.TranslateResourceString(GameTables.RaceNames[migration.Race]);
            string formattedText = AbilityRules.Format(UI.Engine.TranslateResourceString(s_relationPlusFormat), arguments: [raceNamesText, 10]);
            MigrateInfoLabel.Text = MigrateInfoLabel.Text + formattedText;
            CityButton1.Visible = true;
            string migrate = UI.Engine.TranslateResourceString(s_migrateText);
            CityButton1.Text = migrate;
            _heldMigrationRace = migration.Race;
        }
        else
        {
            MigrationRaceList.Selected = -1;
            MigrationTurnsList.Selected = -1;
            MigrationRelationList.Selected = -1;
            MigrateInfoLabel.Text = "";
            MigrateTurnsLabel.Text = "-";
            UpgradeInfoLabel.Text = "";
            CityButton1.Visible = false;
            _heldMigrationRace = null;
        }
    }

    // AoWCityScreen.pas:972
    // A rebuild chooses the held race after the button is hidden. Every other call chooses the first race (deviations.md section 160).
    public void SelectAction(CityAction action, bool rebuilding = false)
    {
        if (_mode != CityPage.Activity)
        {
            SetMode(CityPage.Activity);
        }

        _action = action;
        if (action != CityAction.Migrate)
        {
            _heldMigrationRace = null;
        }
        UpgradePanel.Visible = false;
        UnitPanel.Visible = false;
        MigratePanel.Visible = false;
        UpgradePicture.CurrentImage = 21;
        UpgradeCostLabel.Text = "-";
        UpgradeTurnsLabel.Text = "-";
        UpgradeInfoLabel.Text = "";
        CityButton1.Visible = false;
        CityButton2.Visible = false;
        ActivityOf(_action)?.Show(rebuilding);

        PreviousCityButton.Visible = false;
        NextCityButton.Visible = false;
    }

    // AoWCityScreen.pas:1099
    public void UpdateInfo()
    {
        string name = City.GetName();
        StructureNameLabel.Text = name;
        PopulationHeader.Items.Clear();
        string population = UI.Engine.TranslateResourceString(s_populationText);
        _ = PopulationHeader.Items.Add($"{population}:");
        string raceNamesPlural = UI.Engine.TranslateResourceString(GameTables.RaceNamesPluralTexts[City.Race]);
        _ = PopulationHeader.Items.Add($" {raceNamesPlural}");
        string status = UI.Engine.TranslateResourceString(StatusText);
        _ = PopulationHeader.Items.Add($"{status}:");
        City.CivilStatus civilStatus = City.GetCivilStatus();
        string civilStatusText = UI.Engine.TranslateResourceString(CivilStatusTexts[(int)civilStatus]);
        _ = PopulationHeader.Items.Add($" {civilStatusText}");
        PopulationMemo.Items.Clear();
        City.ListCivilStatusInfo(PopulationMemo.Items);
        IncomeHeader.Items.Clear();
        string income = UI.Engine.TranslateResourceString(GameText.IncomeText);
        _ = IncomeHeader.Items.Add(income);
        string xGold = UI.Engine.TranslateResourceString(GameText.GoldFormat);
        string format = AbilityRules.Format(" " + xGold, arguments: [City.Income.ToString(CultureInfo.InvariantCulture)]);
        _ = IncomeHeader.Items.Add(format);
        IncomeMemo.Items.Clear();
        IncomeGoldMemo.Items.Clear();
        City.ListIncomeInfo(IncomeMemo.Items, values: IncomeGoldMemo.Items);
        EnhancementsHeader.Items.Clear();
        string enhancements = UI.Engine.TranslateResourceString(s_enhancementsText);
        _ = EnhancementsHeader.Items.Add(enhancements);
        EnhancementsMemo.Items.Clear();
        City.ListEnhancementsInfo(EnhancementsMemo.Items);
        if (_migrations is not null)
        {
            try
            {
                _migrations.Dispose();
            }
            finally
            {
                _migrations = null;
            }
        }

        _migrations = City.CreateMigrationSelection();
        string raceNamesPluralText = UI.Engine.TranslateResourceString(GameTables.RaceNamesPluralTexts[City.Race]);
        CurrentRaceLabel.Text = raceNamesPluralText;
        Status playerRelation = UI.Engine.StrategicMap.Races.GetRace(City.Race).GetPlayerRelation(City.Player);
        string statusText = UI.Engine.TranslateResourceString(GameTables.StatusTexts[(int)playerRelation]);
        CurrentRelationLabel.Text = statusText;
        MigrationRaceList.Items.Clear();
        MigrationTurnsList.Items.Clear();
        MigrationRelationList.Items.Clear();
        if (_migrations is not null)
        {
            for (int i = 0, last = _migrations.Count - 1; i <= last; i++)
            {
                MigrationItem itemRace = _migrations[i];
                string raceName = UI.Engine.TranslateResourceString(GameTables.RaceNamesPluralTexts[itemRace.Race]);
                MigrationItem? migrationItem = _migrations[i];
                _ = MigrationRaceList.Items.AddObject(raceName, item: migrationItem);
                MigrationItem itemTime = _migrations[i];
                _ = MigrationTurnsList.Items.Add(itemTime.Time.ToString(CultureInfo.InvariantCulture));
                MigrationItem itemRelation = _migrations[i];
                string relationText = UI.Engine.TranslateResourceString(GameTables.StatusTexts[(int)itemRelation.Relation]);
                _ = MigrationRelationList.Items.Add(relationText);
            }
        }

        OrderMigration();
        QueueList.Items.Clear();
        for (int i = 0, last = City.Production.Queue.Count - 1; i <= last; i++)
        {
            string orderName = City.Production.Queue[i].GetName();
            _ = QueueList.Items.Add($"{(i + 1).ToString(CultureInfo.InvariantCulture)}. {orderName}");
        }

        for (int i = City.Production.Queue.Count; i < UIGraphics.MinimumShownQueueLines; i++)
        {
            string emptyQueue = UI.Engine.TranslateResourceString(GameText.EmptyQueueText);
            _ = QueueList.Items.Add($"{(i + 1).ToString(CultureInfo.InvariantCulture)}. {emptyQueue}");
        }

        int count = City.Production.Queue.Count;
        if (QueueList.Selected >= count)
        {
            int queueCount = City.Production.Queue.Count;
            QueueList.Selected = queueCount - 1;
            _queueIndex = QueueList.Selected;
        }

        LoopQueueCheckBox.Checked = City.Production.LoopQueue;
        if (City.ActiveAction != CityAction.None)
        {
            string nameProgressive = City.Production.Queue[0].GetNameProgressive();
            ActiveActionLabel.Text = nameProgressive;
            if (City.Production.Settings.TurnsLeft != -1)
            {
                string formatTurnsLeftString = DurationText.FormatTurnsLeftString(UI.Engine, turns: City.Production.Settings.TurnsLeft);
                ActiveActionTurnsLabel.Text = formatTurnsLeftString;
                ActiveActionTurnsLabel.Visible = true;
                ActiveActionTurnsLabel.TextColor = new Color(118, 131, 103);
                ActiveActionTurnsBar.Min = 0;
                ActiveActionTurnsBar.Max = City.Production.Settings.TurnsTotal;
                ActiveActionTurnsBar.Position = City.Production.Settings.TurnsTotal - City.Production.Settings.TurnsLeft;

                ActiveActionTurnsBar.Visible = true;
            }
            else
            {
                ActiveActionTurnsLabel.Visible = false;
                ActiveActionTurnsBar.Visible = false;
            }

            // An active action comes from the active order.
            int activityImage = City.ActiveOrder!.ActivityImage(City);
            CurrentActionImage.CurrentImage = activityImage;
        }
        else
        {
            if (City.Production.Queue.Count == 0)
            {
                string producingMerchandise = UI.Engine.TranslateResourceString(GameText.ProducingMerchandiseText);
                ActiveActionLabel.Text = producingMerchandise;
                string defaultText = UI.Engine.TranslateResourceString(GameText.DefaultText);
                ActiveActionTurnsLabel.Text = $"({LowerCase(defaultText)})";
                ActiveActionTurnsLabel.TextColor = new Color(118, 131, 103);
                ActiveActionTurnsBar.Visible = false;
                CurrentActionImage.CurrentImage = s_merchandise.ActivityImage(City);
            }
            else
            {
                string nameProgressive = City.Production.Queue[0].GetNameProgressive();
                ActiveActionLabel.Text = nameProgressive;
                ProductionItem? queue = City.Production.Queue[0];
                ActiveActionTurnsLabel.Text = City.Production.CanExecuteProduction(queue).Text ?? "";
                ActiveActionTurnsLabel.TextColor = Color.Red;
                ActiveActionTurnsBar.Visible = false;
                int activityImage = City.Production.Queue[0].Order.ActivityImage(City);
                CurrentActionImage.CurrentImage = activityImage;
            }
        }

        if (_mode == CityPage.Activity && _action != CityAction.None)
        {
            SelectAction(_action, rebuilding: true);
        }

        Window.IsDrawn = false;
    }

    // AoWCityScreen.pas:1200
    public void ProductionEvent(CityProductionEventLog eventValue)
    {
        // The log opens the screen in the call that tested its city.
        ShowCity(eventValue.GetCity()!);
        SetMode(CityPage.Activity);
        SelectDefaultAction();
    }

    // AoWCityScreen.pas:1207
    public void CityChanged(object sender)
    {
        if (Window.Visible && sender == CityOrNull)
        {
            if (City.Player == UI.Engine.StrategicMap.SeatedPlayer)
            {
                UpdateInfo();
            }
            else
            {
                Window.Visible = false;
            }
        }
    }

    // AoWCityScreen.pas:245
    public void ShowCity(City city)
    {
        Reset();
        City = city;
        BindCitySubject();
        UpdateInfo();
        SetMode(CityPage.Info);
        FreePreview();
        RandomBattleMapGenerator generator = new(UI.Engine);
        _preview = generator.BuildGuardedPreview(hexX: City.HexX, hexY: City.HexY, hexLevel: City.HexLevel);
        if (_preview is null)
        {
            _viewX = MapPicture.DefaultPosition;
            _viewY = MapPicture.DefaultPosition;
        }
        else
        {
            ArmyHSList armies = new(null)
            {
                Holder = UI.Engine
            };
            _ = City.ListArmies(armies);
            for (int i = 0, last = armies.Count - 1; i <= last; i++)
            {
                ArmyHexSprite army = armies[i];
                int armyHexY = army.HexY;
                int hexX = army.HexX;
                int cityHexY = City.HexY;
                int direction = HexGeometry.DeltaHexToHexNumber(City.HexX, cityHexY, hexX, armyHexY);
                for (int j = 0, lastJ = army.Army.Units.Count - 1; j <= lastJ; j++)
                {
                    _ = CombatMap.PlaceOverviewUnit(unit: army.Army.Units.GetUnitOrNull(j), map: _preview, position: direction, index: j);
                }
            }

            armies.Dispose();
            MapObject? mapObject = _preview.CenterViewLocation;
            if (mapObject is not null)
            {
                int mapObjectHexY = mapObject.HexY;
                (_viewX, _viewY) = HexGeometry.HexToPixel(mapObject.HexX, mapObjectHexY);
                _viewX = _viewX + (HexGeometry.ColumnPixels / 2) - (MapView.WinWidth / 2);
                _viewY = _viewY + (HexGeometry.RowPixels / 2) - (FullPictureHeight / 2);
            }
            else
            {
                _viewX = MapPicture.DefaultPosition;
                _viewY = MapPicture.DefaultPosition;
            }
        }

        UI.Engine.StrategicMap.TutorialControl.ShowMessage(56, immediate: true, onceOnly: true);
        UI.General.Manager.OverlayPriority = WindowManager.ModalOverlayPriority;
        Window.Visible = true;
    }

    // The action of each of the six slots below the units.
    private static CityAction ActionOf(int slot) => slot switch
    {
        0 => CityAction.Trade,
        1 => CityAction.Upgrade,
        2 => CityAction.Fortify,
        3 => CityAction.Migrate,
        4 => CityAction.Loot,
        5 => CityAction.Raze,
        _ => CityAction.None,
    };

    // AoWCityScreen.pas:302
    public void ActivityChange(CheckBox sender, int slot)
    {
        UI.General.PlayButtonSound(ButtonSound.Check);
        if (sender.Checked)
        {
            ResetChecks();
            SelectAction(ActionOf(slot));
            sender.Checked = true;
        }
    }

    // AoWCityScreen.pas:313
    public void ActivityDoubleClick(CheckBox sender, int slot)
    {
        if (ActionOf(slot) != CityAction.Migrate)
        {
            ResetChecks();
            SelectAction(ActionOf(slot));
            sender.Checked = true;
            CityBtn1Click();
        }
    }

    // AoWCityScreen.pas:324
    public void ProductionChange(CheckBox sender, int slot)
    {
        UI.General.PlayButtonSound(ButtonSound.Check);
        if (sender.Checked)
        {
            ResetChecks();
            SelectProduction(slot);
            sender.Checked = true;
        }
    }

    // AoWCityScreen.pas:335
    public void ProductionDoubleClick(CheckBox sender, int slot)
    {
        ResetChecks();
        SelectProduction(slot);
        sender.Checked = true;
        CityBtn1Click();
    }

    // AoWCityScreen.pas:343
    public void ProductionsUpdate(CheckBox sender, int slot)
    {
        UnitProduction? unitProduction = City.Production.UnitProductions.GetItemOrNull(slot);
        sender.CaptureInput = unitProduction is not null;
    }

    // AoWCityScreen.pas:348
    public void ActivityPreDraw(CheckBox sender, LockedSurface lockedSurface, int slot)
    {
        if (ActivityOf(ActionOf(slot)) is SlotActivity activity)
        {
            ImageDraw.Required(UI.Graphics.CityWindow, index: activity.Picture).Show(ActivityPanel2.AbsoluteLeft + sender.WinLeft + 2, ActivityPanel2.AbsoluteTop + sender.WinTop + 2, lockedSurface);
        }
    }

    // AoWCityScreen.pas:354
    public void CityBtn1Click()
    {
        switch (_mode)
        {
            case CityPage.Info:
                SetMode(CityPage.Activity);
                SelectDefaultAction();
                UI.Engine.StrategicMap.TutorialControl.ShowMessage(57, immediate: true, onceOnly: true);
                break;
            case CityPage.Activity:
                ActivityOf(_action)?.Start();
                break;
            case CityPage.Queue:
                if (_queueIndex != -1)
                {
                    _ = City.Production.DeleteProduction(_queueIndex);
                }

                break;
            default:
                break;
        }
    }

    // AoWCityScreen.pas:437
    public void CityBtn2Click()
    {
        switch (_mode)
        {
            case CityPage.Activity:
                ActivityOf(_action)?.Enqueue();
                break;
            case CityPage.Queue:
                if (_queueIndex == 0)
                {
                    if (UI.Engine.StrategicMap.WarnUnlessAllowed(City.Production.RetryProductionExecution()))
                    {
                        SetMode(CityPage.Info);
                    }
                }

                break;
            case CityPage.Info:
            default:
                break;
        }
    }

    // AoWCityScreen.pas:465
    public void CityBtn3Click()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (_mode == CityPage.Info)
        {
            Window.Visible = false;
        }
        else
        {
            SetMode(CityPage.Info);
        }

        UI.Engine.StrategicMap.TutorialControl.ShowMessage(60, immediate: true, onceOnly: true);
    }

    // AoWCityScreen.pas:472
    public void PreDrawProductions(CheckBox sender, LockedSurface lockedSurface, int slot)
    {
        UnitShowInfo info = default;
        Rect slotRectangle = new(ActivityPanel.AbsoluteLeft + sender.WinLeft, ActivityPanel.AbsoluteTop + sender.WinTop, ActivityPanel2.AbsoluteLeft + sender.WinLeft + sender.WinWidth, ActivityPanel.AbsoluteTop + sender.WinTop + sender.WinHeight);
        // { Original uses two different panels. }
        UnitProduction? unitProduction = City.Production.UnitProductions.GetItemOrNull(slot);
        if (unitProduction is not null)
        {
            Unit? unit = City.Production.CreateUnitProduction(slot);
            info.Direction = UnitHexSprite.DefaultDirection;
            info.Overlays = UnitOverlayModes.None;
            info.Animation = 0;
            info.Frame = 0;
            info.Looped = false;
            if (!unitProduction.Researched)
            {
                ImageDraw.Required(UI.Graphics.CityWindow, index: UIGraphics.CitySlotShadePicture).Show(slotRectangle.Left + 2, slotRectangle.Top + 2, lockedSurface);
                info.Direction = 5;
                _ = (unit?.Show(slotRectangle.Left - UIGraphics.CitySlotUnitShift, slotRectangle.Top, lockedSurface, info));

                BlendTable lookupTable = GraphicsState.AlphaBlendTable.GetLookupTables(UIGraphics.UnresearchedProductionOpacity);
                ImageDraw.Required(UI.Graphics.CityWindow, index: UIGraphics.CitySlotShadePicture).ShowBlended(slotRectangle.Left + 2, slotRectangle.Top + 2, lockedSurface, table: lookupTable);
            }
            else
            {
                ImageDraw.Required(UI.Graphics.CityWindow, index: UIGraphics.CitySlotPicture).Show(slotRectangle.Left + 2, slotRectangle.Top + 2, lockedSurface);
                _ = (unit?.Show(slotRectangle.Left - UIGraphics.CitySlotUnitShift, slotRectangle.Top, lockedSurface, info));
            }

            unit?.Dispose();
        }
        else
        {
            ImageDraw.Required(UI.Graphics.CityWindow, index: UIGraphics.EmptyProductionPicture).Show(slotRectangle.Left + 2, slotRectangle.Top + 2, lockedSurface);
        }
    }

    // AoWCityScreen.pas:508
    public void SortMigrationRacesClick()
    {
        _migrationSort = _migrationSort == MigrationColumnSort.RaceAscending ? MigrationColumnSort.RaceDescending : MigrationColumnSort.RaceAscending;

        SortMigration();
    }

    // AoWCityScreen.pas:515
    public void SortMigrationTurnsClick()
    {
        _migrationSort = _migrationSort == MigrationColumnSort.TurnsAscending ? MigrationColumnSort.TurnsDescending : MigrationColumnSort.TurnsAscending;

        SortMigration();
    }

    // AoWCityScreen.pas:522
    public void SortMigrationRelationClick()
    {
        _migrationSort = _migrationSort == MigrationColumnSort.RelationAscending ? MigrationColumnSort.RelationDescending : MigrationColumnSort.RelationAscending;

        SortMigration();
    }

    // AoWCityScreen.pas:529
    public void MigrationChange(ListBox sender)
    {
        if (_mode != CityPage.Queue)
        {
            SelectMigration(sender.Selected);
        }
    }

    // AoWCityScreen.pas:534
    public void MigrationSBChange(VerticalScrollBar sender)
    {
        MigrationRaceList.ListOffset = sender.Position;
        MigrationTurnsList.ListOffset = sender.Position;
        MigrationRelationList.ListOffset = sender.Position;
    }

    // AoWCityScreen.pas:541
    public void UFaceDraw(UserDrawBox sender, LockedSurface lockedSurface)
    {
        Unit? unit = City.Production.CreateUnitProduction(_productionIndex);
        if (unit is not null)
        {
            Rect faceRectangle = new(UnitPictureFramePanel.AbsoluteLeft + sender.WinLeft + 2, UnitPictureFramePanel.AbsoluteTop + sender.WinTop + 2, UnitPictureFramePanel.AbsoluteLeft + sender.WinLeft + sender.WinWidth - 4, UnitPictureFramePanel.AbsoluteTop + sender.WinTop + sender.WinHeight - 2);
            unit.ShowFace(faceRectangle, lockedSurface);
            unit.Dispose();
        }
    }

    // AoWCityScreen.pas:558
    public void QueueLBChange(ListBox sender)
    {
        int count = City.Production.Queue.Count;
        if (QueueList.Selected < count && _mode != CityPage.Info)
        {
            if (QueueList.Selected != -1)
            {
                _queueIndex = QueueList.Selected;
                ProductionOrder order = City.Production.Queue[_queueIndex].Order;
                CityAction action = order.CityAction;
                if (order is ProduceUnit produce)
                {
                    _productionIndex = produce.Index;
                    bool isIndexInvalid = _productionIndex < 0;
                    if (!isIndexInvalid)
                    {
                        int productionCount = City.Production.UnitProductions.Count;
                        isIndexInvalid = _productionIndex >= productionCount;
                    }

                    if (isIndexInvalid)
                    {
                        _productionIndex = 0;
                    }
                }

                SelectAction(action);
                if (!GateSwitches.EmulateOriginalBugs && order is Migrate migrate)
                {
                    int migrationIndex = HeldRow.IndexOf(
                        MigrationRaceList.Items,
                        holds: item => item is MigrationItem migration && migration.Race == migrate.Race);
                    if (migrationIndex >= 0)
                    {
                        SelectMigration(migrationIndex);
                    }
                }

                SetMode(CityPage.Queue);
                QueueList.Selected = _queueIndex;
                CityButton1.Visible = true;
                string delete = UI.Engine.TranslateResourceString(GameText.DeleteText);
                CityButton1.Text = delete;
                if (_queueIndex == 0 && City.Production.Status == ProductionControlStatus.Waiting)
                {
                    CityButton2.Visible = true;
                    string execute = UI.Engine.TranslateResourceString(GameText.ExecuteText);
                    CityButton2.Text = execute;
                }
                else
                {
                    CityButton2.Visible = false;
                }

                PreviousCityButton.Visible = false;
                NextCityButton.Visible = false;
            }
            else
            {
                SetMode(CityPage.Activity);
                SelectDefaultAction();
            }
        }
        else
        {
            sender.Selected = _mode == CityPage.Queue ? _queueIndex : -1;
        }
    }

    // AoWCityScreen.pas:597
    public void CurrentActionImageDraw(Image sender, LockedSurface lockedSurface)
    {
        UnitShowInfo info = default;
        if (City.Production.Queue.Count != 0)
        {
            if (City.Production.Queue[0].Order.UnitProductionIndex is int index)
            {
                Rect actionRectangle = new(ActiveActionPanel.AbsoluteLeft + sender.WinLeft, ActiveActionPanel.AbsoluteTop + sender.WinTop, ActiveActionPanel.AbsoluteLeft + sender.WinLeft + sender.WinWidth, ActiveActionPanel.AbsoluteTop + sender.WinTop + sender.WinHeight);
                Unit? unit = City.Production.CreateUnitProduction(index);
                if (unit is not null)
                {
                    info.Direction = UnitHexSprite.DefaultDirection;
                    info.Overlays = UnitOverlayModes.None;
                    info.Animation = 0;
                    info.Frame = 0;
                    info.Looped = false;
                    if (!City.Production.UnitProductions[index].Researched)
                    {
                        info.Direction = 5;
                    }

                    _ = unit.Show(actionRectangle.Left - 8, actionRectangle.Top - 5, lockedSurface, info);
                    unit.Dispose();
                }
            }
        }
    }

    // AoWCityScreen.pas:626
    public void LoopQueueBoxChange() => City.Production.SetLoopQueueTo(LoopQueueCheckBox.Checked);

    // AoWCityScreen.pas:631
    public void RacePortraitDraw(Image sender, LockedSurface lockedSurface)
    {
        Rect portraitRectangle = new(PopulationPanel.AbsoluteLeft + sender.WinLeft, PopulationPanel.AbsoluteTop + sender.WinTop, PopulationPanel.AbsoluteLeft + sender.WinLeft + sender.WinWidth, PopulationPanel.AbsoluteTop + sender.WinTop + sender.WinHeight);
        // Every race of the game set has a face.
        UI.Engine.GamePack.RaceResources.GetRaceResource(City.Race).GetFace()!.ShowStretched(portraitRectangle, lockedSurface);
    }

    // AoWCityScreen.pas:641
    public void MapViewDraw(UserDrawBox sender, LockedSurface lockedSurface)
    {
        if (_preview is not null)
        {
            Rect viewRectangle = new(Window.WinLeft + sender.WinLeft, Window.WinTop + sender.WinTop, Window.WinLeft + sender.WinLeft + sender.WinWidth, Window.WinTop + sender.WinTop + sender.WinHeight);
            int width = viewRectangle.Right - viewRectangle.Left;
            int viewWidth = width;
            int maxPixelX = _preview.MaxPixelX;
            if (_viewX + viewWidth + MapPicture.HiddenEdge > maxPixelX)
            {
                _viewX = _preview.MaxPixelX - viewWidth - MapPicture.HiddenEdge;
            }

            if (_viewX < MapPicture.HiddenEdge)
            {
                _viewX = MapPicture.HiddenEdge;
            }

            int viewY = FirstPictureRow(_preview);
            if (MissingRows == 0)
            {
                _viewY = viewY;
            }

            LockedSurface viewSurfaceDescription = LockedSurface.CreateFrom(lockedSurface, region: viewRectangle);
            _preview.SetExplorationEnabled(false);
            _preview.SetFogEnabled(false);
            _ = _preview.SetViewPort(_viewX, viewY, mapLevel: 0, width, viewRectangle.Bottom - viewRectangle.Top);
            _preview.UpdateStaticScene();
            _preview.UpdateDynamicScene();
            _preview.DrawStaticScene(in viewSurfaceDescription);
            _preview.DrawDynamicScene(viewSurfaceDescription);
        }
    }

    // AoWCityScreen.pas:668
    [SuppressMessage("Style", "IDE0010:Populate switch", Justification = "A key this method does not read does nothing.")]
    public void DlgKeyDown(in VirtualKey key, ShiftStates shift)
    {
        switch (key)
        {
            case VirtualKey.Left:
                _viewX -= MapPicture.KeyStep;
                MapView.IsDrawn = false;
                break;
            case VirtualKey.Right:
                _viewX += MapPicture.KeyStep;
                MapView.IsDrawn = false;
                break;
            case VirtualKey.Up:
                ScrollPicture(-MapPicture.KeyStep);
                MapView.IsDrawn = false;
                break;
            case VirtualKey.Down:
                ScrollPicture(MapPicture.KeyStep);
                MapView.IsDrawn = false;
                break;
            case VirtualKey.Escape:
                Window.Visible = false;
                break;
            default:
                break;
        }
    }

    // AoWCityScreen.pas:679
    public void MapViewUpdate()
    {
        CombatMap? preview = _preview;
        preview?.NewFrame();

        MapView.IsDrawn = MapView.IsDrawn && (UI.Engine.StrategicMap.Frame & 1) != 0;
    }

    // AoWCityScreen.pas:688
    public void DlgHide() => CloseCity();

    // AoWCityScreen.pas:693
    public void UAbilitiesLBMouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        if (button == MouseButton.Right && UnitAbilitiesList.Selected > -1)
        {
            object? objectValue = UnitAbilitiesList.Items.Objects[UnitAbilitiesList.Selected];
            Ability? ability = UI.Engine.GamePack.AbilityControl[AbilityId.FromInt32(ObjectToInt(objectValue))];
            if (ability is not null)
            {
                UI.InfoBanner.ShowInfo(ability.GetName(null), description: ability.Description);
            }
        }
    }

    // Debug Mode keeps another player's city open. A missing city still ends the walk (deviations.md section 160).
    private void BindCitySubject()
        => Window.HasSubject = () => CityOrNull is null || City.Player == UI.Engine.StrategicMap.SeatedPlayer || UI.Engine.Debug;

    private bool ContinueOwnedWalk()
    {
        BindCitySubject();
        if (!Window.ValidateSubject())
        {
            return false;
        }

        StrategicMap map = UI.Engine.StrategicMap;
        Player owner = map.Players[map.SeatedPlayer];
        int start = owner.Structures.FindChildIndex(CityOrNull);
        if (start < 0 || owner.Structures.Count == 0)
        {
            Window.Visible = false;
            return false;
        }

        return true;
    }

    // AoWCityScreen.pas:1168
    public void PPrevClick()
    {
        if (!ContinueOwnedWalk())
        {
            return;
        }

        StrategicMap strategicMap = UI.Engine.StrategicMap;
        int start = strategicMap.Players[strategicMap.SeatedPlayer].Structures.FindChildIndex(CityOrNull);
        int index = start;
        index -= 1;
        if (index < 0)
        {
            StrategicMap engineStrategicMap = UI.Engine.StrategicMap;
            index = engineStrategicMap.Players[engineStrategicMap.SeatedPlayer].Structures.Count - 1;
        }

        while (index != start)
        {
            StrategicMap getStructureStrategicMap = UI.Engine.StrategicMap;
            PlayerStructure? structure = getStructureStrategicMap.Players[getStructureStrategicMap.SeatedPlayer].Structures[index];
            if (structure is City city)
            {
                index = start + 1;
                ShowCity(city);
            }

            index += -1;
            if (index < 0)
            {
                StrategicMap getCountStrategicMap = UI.Engine.StrategicMap;
                index = getCountStrategicMap.Players[getCountStrategicMap.SeatedPlayer].Structures.Count - 1;
            }
        }
    }

    // AoWCityScreen.pas:1190
    public void PNextClick()
    {
        if (!ContinueOwnedWalk())
        {
            return;
        }

        StrategicMap strategicMap = UI.Engine.StrategicMap;
        int start = strategicMap.Players[strategicMap.SeatedPlayer].Structures.FindChildIndex(CityOrNull);
        int index = start + 1;
        StrategicMap engineStrategicMap = UI.Engine.StrategicMap;
        if (index >= engineStrategicMap.Players[engineStrategicMap.SeatedPlayer].Structures.Count)
        {
            index = 0;
        }

        while (index != start)
        {
            StrategicMap getStructureStrategicMap = UI.Engine.StrategicMap;
            PlayerStructure? structure = getStructureStrategicMap.Players[getStructureStrategicMap.SeatedPlayer].Structures[index];
            if (structure is City city)
            {
                index = start - 1;
                ShowCity(city);
            }

            index += 1;
            StrategicMap getCountStrategicMap = UI.Engine.StrategicMap;
            if (index >= getCountStrategicMap.Players[getCountStrategicMap.SeatedPlayer].Structures.Count)
            {
                index = 0;
            }
        }
    }

    private static readonly string s_cityFortifyText = "Improves town defenses. Ground based attackers must breach the wall to enter town. First level of fortification is a wooden pallisade, the second level is a stone wall.";
    private static readonly string s_cityLootText = "Pillages the town, taking 1 turn per city hex, after which the town is turned to ruins. The amount of gold depends on the city size. Looting decreases your relation with the population's race!";
    private static readonly string s_cityRazeText = "Destroys the town instantly by burning it to the ground. Razing is faster as the loot option, but doens't deliver any gold. Razing decreases your relation with the population's race!";
    private static readonly string s_cityTradeText = "When producing merchandise, a city's income increases by 25%.";
    private static readonly string s_cityUpgradeText = "Upgrades the infrastructure of the town with the technology to buy more powerful units.";
    private static readonly string s_enhancementsText = "Enhancements";
    private static readonly string s_migrateText = "Migrate";
    private static readonly string s_populationText = "Population";

    internal static string StatusText { get; } = "Status";

    private static readonly string s_relationMinusFormat = "%s Relation %d";
    private static readonly string s_relationPlusFormat = "%s Relation +%d";

    internal static ImmutableArray<string> CivilStatusTexts { get; } = [LayerText.UnrulyText, LayerText.UnrestText, LayerText.StableText, LayerText.ContentText, LayerText.CheerfulText, "Oppressed", "Enslaved"];
}
