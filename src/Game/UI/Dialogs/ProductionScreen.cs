// Translated from AoWProdScreen.pas.
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.Events;
using Aow.Game.Magic;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Game.World.Structures;
using Aow.Graphics;
using Aow.Rtl;
using static Aow.Rtl.DelphiTextCompare;
using static Aow.Rtl.IntegerObjects;

namespace Aow.Game.UI.Dialogs;

// view, place, production, queue, mode, preview, images
public sealed partial class ProductionScreen(UIContext ui) : UIModule(ui)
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
    public Button MainButton3 { get; private set; } = null!;
    public Button MainButton1 { get; private set; } = null!;
    public ListBox QueueList { get; private set; } = null!;
    public Panel ActivityPanel { get; private set; } = null!;
    public Panel InfoPanel2 { get; private set; } = null!;
    public Label ActiveActionLabel { get; private set; } = null!;
    public Label ActiveActionTurnsLabel { get; private set; } = null!;
    public Panel ActivityPanel2 { get; private set; } = null!;
    public Gauge ActiveActionTurnsBar { get; private set; } = null!;
    public Button MainButton2 { get; private set; } = null!;
    public Panel InfoPanel { get; private set; } = null!;
    public Frame PlacePictureFrame { get; private set; } = null!;
    public Memo PlaceInfoMemo { get; private set; } = null!;
    public Frame IncomePictureFrame { get; private set; } = null!;
    public Memo IncomeMemo { get; private set; } = null!;
    public Memo IncomeHeader { get; private set; } = null!;
    public Label QueueLabel { get; private set; } = null!;
    public CheckBox LoopQueueCheckBox { get; private set; } = null!;
    public Label RepeatLabel { get; private set; } = null!;
    public Panel ActiveActionPanel { get; private set; } = null!;
    public Image CurrentActionImage { get; private set; } = null!;
    public Panel UnitPictureFramePanel { get; private set; } = null!;
    public Image UpgradePicture { get; private set; } = null!;
    public Label UpgradeCostLabel { get; private set; } = null!;
    public Label UpgradeTurnsLabel { get; private set; } = null!;
    public Memo IncomeValuesMemo { get; private set; } = null!;
    public Button SphereButton { get; private set; } = null!;
    public UserDrawBox MapView { get; private set; } = null!;
    public Button NextButton { get; private set; } = null!;
    public Button PreviousButton { get; private set; } = null!;

    private int _viewX;
    private int _viewY;

    // The place that the open screen shows. ShowPlace sets it and the hide clears it.
    [AllowNull]
    private ProductionPlace Place { get; set; }

    private ProductionPlace? PlaceOrNull => Place;

    private int _productionIndex;
    private int _queueIndex;
    /// <summary>Slots 0 to 3 are the four units of the place. The trade slot and the raze slot follow them.</summary>
    private const int LastUnitSlot = 3;
    private const int TradeSlot = 4;
    private const int RazeSlot = 5;

    private PlacePage _mode;
    private CombatMap? _preview;

    // AoWProdScreen.pas:590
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

    // AoWProdScreen.pas:617
    public void ResetChecks()
    {
        Action1CheckBox.Checked = false;
        Action2CheckBox.Checked = false;
        Action3CheckBox.Checked = false;
        Action4CheckBox.Checked = false;
        Action5CheckBox.Checked = false;
        Action6CheckBox.Checked = false;
    }

    // AoWProdScreen.pas:627
    public void Reset()
    {
        _mode = PlacePage.Info;
        InfoPanel.Visible = true;
        InfoPanel2.Visible = true;
        ActivityPanel.Visible = false;
        ActivityPanel2.Visible = false;
        UnitPanel.Visible = false;
        UpgradePanel.Visible = false;
        MainButton1.Visible = true;
        string options = UI.Engine.TranslateResourceString(GameText.OptionsText);
        MainButton1.Text = options;
        MainButton2.Visible = false;
        PreviousButton.Visible = !MainButton2.Visible;
        NextButton.Visible = !MainButton2.Visible;
        LeftShadow.Visible = UI.Engine.AnimationDetail != 0;
        RightShadow.Visible = UI.Engine.AnimationDetail != 0;
        Oval.Visible = UI.Engine.AnimationDetail != 0;
        _queueIndex = -1;
        QueueList.Selected = -1;
        string queue = UI.Engine.TranslateResourceString(GameText.QueueText);
        QueueLabel.Text = queue;
        string repeat = UI.Engine.TranslateResourceString(GameText.RepeatText);
        RepeatLabel.Text = repeat;
        FreePreview();
    }

    // AoWProdScreen.pas:652
    public void ClosePlace()
    {
        Reset();
        Place = null;
        UI.General.Manager.OverlayPriority = 0;
    }

    // AoWProdScreen.pas:659
    private void SetMode(PlacePage mode)
    {
        _mode = mode;
        switch (_mode)
        {
            case PlacePage.Info:
                InfoPanel.Visible = true;
                InfoPanel2.Visible = true;
                ActivityPanel.Visible = false;
                ActivityPanel2.Visible = false;
                string change = UI.Engine.TranslateResourceString(GameText.ChangeText);
                MainButton1.Text = change;
                MainButton2.Visible = false;
                PreviousButton.Visible = !MainButton2.Visible;
                NextButton.Visible = !MainButton2.Visible;
                string exit = UI.Engine.TranslateResourceString(LayerText.ExitText);
                MainButton3.Text = exit;
                QueueList.Selected = -1;
                break;
            case PlacePage.Activity:
                ResetChecks();
                QueueList.Selected = -1;
                InfoPanel.Visible = false;
                InfoPanel2.Visible = false;
                ActivityPanel.Visible = true;
                ActivityPanel2.Visible = true;
                string info = UI.Engine.TranslateResourceString(GameText.InfoText);
                MainButton1.Text = info;
                string done = UI.Engine.TranslateResourceString(GameText.DoneText);
                MainButton3.Text = done;
                break;
            case PlacePage.Queue:
                ResetChecks();
                QueueList.Selected = -1;
                InfoPanel.Visible = false;
                InfoPanel2.Visible = false;
                ActivityPanel.Visible = true;
                ActivityPanel2.Visible = true;
                string infoText = UI.Engine.TranslateResourceString(GameText.InfoText);
                MainButton1.Text = infoText;
                string doneText = UI.Engine.TranslateResourceString(GameText.DoneText);
                MainButton3.Text = doneText;
                break;
            default:
                break;
        }
    }

    // AoWProdScreen.pas:698
    public void SelectDefaultAction()
    {
        ResetChecks();
        Action1CheckBox.Checked = true;
        SelectProduction(0);
    }

    // AoWProdScreen.pas:705
    public void ProductionEvent(ProductionPlaceEventLog eventValue)
    {
        // The log opens the screen in the call that tested its place.
        ShowPlace(eventValue.GetProductionPlace()!);
        SetMode(PlacePage.Activity);
        SelectDefaultAction();
    }

    // AoWProdScreen.pas:712
    public void PlaceChanged(object sender)
    {
        if (Window.Visible && sender == PlaceOrNull)
        {
            if (Place.Player == UI.Engine.StrategicMap.SeatedPlayer)
            {
                UpdateInfo();
            }
            else
            {
                Window.Visible = false;
            }
        }
    }

    // AoWProdScreen.pas:729
    public void SelectProduction(int index)
    {
        if (_mode != PlacePage.Activity)
        {
            SetMode(PlacePage.Activity);
        }

        UpgradePanel.Visible = false;
        UnitPanel.Visible = false;
        _productionIndex = index;
        UpgradePicture.CurrentImage = 21;
        UpgradeCostLabel.Text = "-";
        UpgradeTurnsLabel.Text = "-";
        MainButton1.Visible = false;
        MainButton2.Visible = false;
        PreviousButton.Visible = !MainButton2.Visible;
        NextButton.Visible = !MainButton2.Visible;
        switch (_productionIndex)
        {
            case >= 0 and <= LastUnitSlot:
                Unit? u = Place.ProductionControl.CreateUnitProduction(_productionIndex);
                if (u is not null)
                {
                    UnitPanel.Visible = true;
                    int attack = u.GetAttack();
                    UnitAttackLabel.Text = attack.ToString(CultureInfo.InvariantCulture);
                    int defense = u.GetDefense();
                    UnitDefenseLabel.Text = defense.ToString(CultureInfo.InvariantCulture);
                    int resistance = u.GetResistance();
                    UnitResistanceLabel.Text = resistance.ToString(CultureInfo.InvariantCulture);
                    int damage = u.GetDamage();
                    UnitDamageLabel.Text = damage.ToString(CultureInfo.InvariantCulture);
                    int hits = u.Hits;
                    UnitHitsLabel.Text = hits.ToString(CultureInfo.InvariantCulture);
                    int moves = u.Moves;
                    UnitMovesLabel.Text = moves.ToString(CultureInfo.InvariantCulture);
                    MoveTypes moveTypes = u.MoveTypes;
                    int moveTypesToInt32 = UI.General.MoveTypesToInt32(moveTypes);
                    UnitMovesIcon.CurrentImage = moveTypesToInt32;
                    Units.Alignment alignment = u.GetAlignment();
                    string alignmentText = UI.Engine.TranslateResourceString(GameText.AlignmentTexts[(int)alignment]);
                    string format = AbilityRules.Format(UI.Engine.TranslateResourceString(GameText.AlignmentFormat), arguments: [alignmentText]);
                    UnitAlignmentLabel.Text = format;
                    int unitLevel = u.UnitLevel;
                    string formattedText = AbilityRules.Format(UI.Engine.TranslateResourceString(GameText.LevelFormat), arguments: [unitLevel.ToString(CultureInfo.InvariantCulture)]);
                    int upkeep = u.GetUpkeep();
                    string format2 = AbilityRules.Format(UI.Engine.TranslateResourceString(GameText.UpkeepFormat), arguments: [upkeep]);
                    UnitLevelLabel.Text = $"{formattedText} / {format2}";
                    UnitAbilitiesList.Items.Clear();
                    u.ListAbilities(UnitAbilitiesList.Items);
                    if (Place.ProductionControl.UnitProductions[_productionIndex].Researched)
                    {
                        MainButton1.Visible = true;
                        string produce = UI.Engine.TranslateResourceString(GameText.ProduceText);
                        MainButton1.Text = produce;
                        bool queueLocked = Place.ProductionControl.IsQueueLocked();
                        MainButton2.Visible = !queueLocked;
                        string queue = UI.Engine.TranslateResourceString(GameText.QueueText);
                        MainButton2.Text = queue;
                        string name = u.GetName();
                        string format3 = AbilityRules.Format(UI.Engine.TranslateResourceString(GameText.ProduceFormat), arguments: [name]);
                        UnitLabel.Text = format3;
                        int unitProductionGold = Place.ProductionControl.UnitProductionGold(_productionIndex);
                        UnitCostLabel.Text = unitProductionGold.ToString(CultureInfo.InvariantCulture);
                        int unitProductionTime = Place.ProductionControl.UnitProductionTime(_productionIndex);
                        UnitTurnsLabel.Text = unitProductionTime.ToString(CultureInfo.InvariantCulture);
                    }
                    else
                    {
                        MainButton1.Visible = true;
                        string install = UI.Engine.TranslateResourceString(GameText.InstallText);
                        MainButton1.Text = install;
                        bool queueLocked = Place.ProductionControl.IsQueueLocked();
                        MainButton2.Visible = !queueLocked;
                        string queue = UI.Engine.TranslateResourceString(GameText.QueueText);
                        MainButton2.Text = queue;
                        string name = u.GetName();
                        string format3 = AbilityRules.Format(UI.Engine.TranslateResourceString(GameText.InstallFormat), arguments: [name]);
                        UnitLabel.Text = format3;
                        int unitResearchGold = Place.ProductionControl.UnitResearchGold(_productionIndex);
                        UnitCostLabel.Text = unitResearchGold.ToString(CultureInfo.InvariantCulture);
                        int unitResearchTime = Place.ProductionControl.UnitResearchTime(_productionIndex);
                        UnitTurnsLabel.Text = unitResearchTime.ToString(CultureInfo.InvariantCulture);
                    }

                    PreviousButton.Visible = !MainButton2.Visible;
                    NextButton.Visible = !MainButton2.Visible;
                    u.Dispose();
                }
                else
                {
                    UnitPanel.Visible = false;
                }

                break;
            case TradeSlot:
                MainButton1.Visible = true;
                string productionName = new Trade(0).Name(Place.ProductionControl);
                MainButton1.Text = productionName;
                bool fProductionControlQueueLocked = Place.ProductionControl.IsQueueLocked();
                MainButton2.Visible = !fProductionControlQueueLocked;
                string queueText = UI.Engine.TranslateResourceString(GameText.QueueText);
                MainButton2.Text = queueText;
                PreviousButton.Visible = !MainButton2.Visible;
                NextButton.Visible = !MainButton2.Visible;
                if (Place.MagicSphere == MagicSphere.None)
                {
                    string produceMerchandiseText = UI.Engine.TranslateResourceString(s_produceMerchandiseText);
                    UpgradeMemo.Items.Text = produceMerchandiseText;
                }
                else
                {
                    string generateExtraPowerText = UI.Engine.TranslateResourceString(s_generateExtraPowerText);
                    UpgradeMemo.Items.Text = generateExtraPowerText;
                }

                UpgradePanel.Visible = true;
                UpgradePicture.CurrentImage = Place.MagicSphere != MagicSphere.None ? 28 : 27;

                UpgradeLabel.Text = MainButton1.Text;
                break;
            case RazeSlot:
                MainButton1.Visible = true;
                string raze = UI.Engine.TranslateResourceString(GameText.RazeText);
                MainButton1.Text = $"{raze}!";
                PreviousButton.Visible = false;
                NextButton.Visible = false;
                string fPlaceName = Place.GetName();
                string format4 = AbilityRules.Format(UI.Engine.TranslateResourceString(s_productionPlaceRazeFormat), arguments: [fPlaceName]);
                UpgradeMemo.Items.Text = format4;
                UpgradePanel.Visible = true;
                UpgradePicture.CurrentImage = 26;
                string razeText = UI.Engine.TranslateResourceString(GameText.RazeText);
                UpgradeLabel.Text = razeText;
                break;
            default:
                break;
        }
    }

    // AoWProdScreen.pas:832
    public void UpdateInfo()
    {
        IncomeHeader.Items.Clear();
        string name = Place.GetName();
        StructureNameLabel.Text = name;
        string income = UI.Engine.TranslateResourceString(GameText.IncomeText);
        _ = IncomeHeader.Items.Add(income);
        if (Place.MagicSphere != MagicSphere.None)
        {
            int power = Place.GetPower();
            string xPower = UI.Engine.TranslateResourceString(s_powerFormat);
            string format = AbilityRules.Format(" " + xPower, arguments: [power.ToString(CultureInfo.InvariantCulture)]);
            _ = IncomeHeader.Items.Add(format);
        }

        if (Place.GetIncome() != 0)
        {
            int fPlaceIncome = Place.GetIncome();
            string xGold = UI.Engine.TranslateResourceString(GameText.GoldFormat);
            string format = AbilityRules.Format(" " + xGold, arguments: [fPlaceIncome.ToString(CultureInfo.InvariantCulture)]);
            _ = IncomeHeader.Items.Add(format);
        }

        if (Place.MagicSphere != MagicSphere.None)
        {
            IncomePictureFrame.ImageLibraryIndexTexture = 64;
            PlacePictureFrame.ImageLibraryTexture = null;
            int sphereImage = SphereImage(Place.MagicSphere);
            SphereButton.SetImageLibraryUIndex(sphereImage);
            SphereButton.Visible = true;
        }
        else
        {
            if (Place is Shipyard)
            {
                IncomeHeader.Items.Clear();
                IncomePictureFrame.ImageLibraryIndexTexture = 68;
            }
            else
            {
                IncomePictureFrame.ImageLibraryIndexTexture = 65;
            }

            PlacePictureFrame.ImageLibraryTexture = UI.Graphics.CityWindow;
            PlacePictureFrame.ImageLibraryIndexTexture = Place is Shipyard ? 67 : 66;

            SphereButton.Visible = false;
        }

        IncomeMemo.Items.Clear();
        IncomeValuesMemo.Items.Clear();
        Place.ListIncomeInfo(IncomeMemo.Items, values: IncomeValuesMemo.Items);
        QueueList.Items.Clear();
        for (int i = 0, last = Place.ProductionControl.Queue.Count - 1; i <= last; i++)
        {
            string name2 = Place.ProductionControl.Queue[i].GetName();
            _ = QueueList.Items.Add($"{(i + 1).ToString(CultureInfo.InvariantCulture)}. {name2}");
        }

        for (int i = Place.ProductionControl.Queue.Count; i < UIGraphics.MinimumShownQueueLines; i++)
        {
            string emptyQueue = UI.Engine.TranslateResourceString(GameText.EmptyQueueText);
            _ = QueueList.Items.Add($"{(i + 1).ToString(CultureInfo.InvariantCulture)}. {emptyQueue}");
        }

        int count = Place.ProductionControl.Queue.Count;
        if (QueueList.Selected >= count)
        {
            int fQueueCount = Place.ProductionControl.Queue.Count;
            QueueList.Selected = fQueueCount - 1;
            _queueIndex = QueueList.Selected;
        }

        LoopQueueCheckBox.Checked = Place.ProductionControl.LoopQueue;
        if (Place.ProductionControl.Status == ProductionControlStatus.Producing)
        {
            string nameProgressive = Place.ProductionControl.Queue[0].GetNameProgressive();
            ActiveActionLabel.Text = nameProgressive;
            if (Place.ProductionControl.Settings.TurnsLeft != -1)
            {
                string formatTurnsLeftString = DurationText.FormatTurnsLeftString(UI.Engine, turns: Place.ProductionControl.Settings.TurnsLeft);
                ActiveActionTurnsLabel.Text = formatTurnsLeftString;
                ActiveActionTurnsLabel.Visible = true;
                ActiveActionTurnsLabel.TextColor = new Color(118, 131, 103);
                ActiveActionTurnsBar.Min = 0;
                ActiveActionTurnsBar.Max = Place.ProductionControl.Settings.TurnsTotal;
                ActiveActionTurnsBar.Position = Place.ProductionControl.Settings.TurnsTotal - Place.ProductionControl.Settings.TurnsLeft;

                ActiveActionTurnsBar.Visible = true;
            }
            else
            {
                ActiveActionTurnsLabel.Visible = false;
                ActiveActionTurnsBar.Visible = false;
            }

            int activityImage = Place.ProductionControl.Queue[0].Order.ActivityImage(Place);
            CurrentActionImage.CurrentImage = activityImage;
        }
        else
        {
            if (Place.ProductionControl.Status == ProductionControlStatus.Idle)
            {
                string currentActivityText = Place.GetCurrentActivityText();
                ActiveActionLabel.Text = currentActivityText;
                string defaultText = UI.Engine.TranslateResourceString(GameText.DefaultText);
                ActiveActionTurnsLabel.Text = $"({LowerCase(defaultText)})";
                ActiveActionTurnsLabel.TextColor = new Color(118, 131, 103);
                if (CompareText(b: UI.Engine.TranslateResourceString(GameText.NoneText), a: ActiveActionLabel.Text) != 0)
                {
                    ActiveActionTurnsLabel.Visible = true;
                    int activityImage = new Trade(0).ActivityImage(Place);
                    CurrentActionImage.CurrentImage = activityImage;
                }
                else
                {
                    ActiveActionTurnsLabel.Visible = false;
                    CurrentActionImage.CurrentImage = UIGraphics.EmptyProductionPicture;
                }

                ActiveActionTurnsBar.Visible = false;
            }
            else
            {
                if (Place.ProductionControl.Status == ProductionControlStatus.Waiting)
                {
                    string nameProgressive = Place.ProductionControl.Queue[0].GetNameProgressive();
                    ActiveActionLabel.Text = nameProgressive;
                    ProductionItem? queue = Place.ProductionControl.Queue[0];
                    ActiveActionTurnsLabel.Text = Place.ProductionControl.CanExecuteProduction(queue).Text ?? "";
                    ActiveActionTurnsLabel.TextColor = Color.Red;
                    ActiveActionTurnsLabel.Visible = true;
                    ActiveActionTurnsBar.Visible = false;
                    int activityImage = Place.ProductionControl.Queue[0].Order.ActivityImage(Place);
                    CurrentActionImage.CurrentImage = activityImage;
                }
            }
        }

        switch (_mode)
        {
            case PlacePage.Activity:
                if (_productionIndex != -1)
                {
                    SelectProduction(_productionIndex);
                }

                break;
            case PlacePage.Queue:
                QueueLBChange();
                break;
            case PlacePage.Info:
            default:
                break;
        }

        Window.IsDrawn = false;
    }

    // AoWProdScreen.pas:180
    public void ShowPlace(ProductionPlace place)
    {
        Reset();
        Place = place;
        BindPlaceSubject();
        UpdateInfo();
        SetMode(PlacePage.Info);
        string text = place.Description.Text;
        PlaceInfoMemo.Items.Text = text;
        FreePreview();
        RandomBattleMapGenerator generator = new(UI.Engine);
        int hexLevel = Place.HexLevel;
        int hexY = Place.HexY;
        int hexX = Place.HexX;
        _preview = generator.BuildGuardedPreview(hexX, hexY, hexLevel);
        if (_preview is not null)
        {
            ArmyHexSprite? army = Place.Owner.FindArmyHexSprite();
            if (army is not null)
            {
                for (int i = 0, last = army.Army.Units.Count - 1; i <= last; i++)
                {
                    _ = CombatMap.PlaceOverviewUnit(unit: army.Army.Units.GetUnitOrNull(i), map: _preview, position: 0, index: i);
                }
            }
        }

        int baseIncome = Place.BaseIncome;
        Action5CheckBox.CaptureInput = baseIncome != 0;
        HexSprite? center = _preview?.CenterViewLocation;
        if (center is not null)
        {
            int fCenterViewLocationHexY = center.HexY;
            (_viewX, _viewY) = HexGeometry.HexToPixel(center.HexX, fCenterViewLocationHexY);
            _viewX = _viewX + 16 - (MapView.WinWidth / 2);
            _viewY = _viewY + 16 - (MapView.WinHeight / 2);
        }
        else
        {
            _viewX = 800;
            _viewY = 800;
        }

        UI.General.Manager.OverlayPriority = WindowManager.ModalOverlayPriority;
        Window.Visible = true;
    }

    // AoWProdScreen.pas:231
    public void ActivityChange(CheckBox sender, int slot)
    {
        UI.General.PlayButtonSound(ButtonSound.Check);
        if (sender.Checked)
        {
            ResetChecks();
            SelectProduction(slot);
            sender.Checked = true;
        }
    }

    // AoWProdScreen.pas:242
    public void ActivityDoubleClick(CheckBox sender, int slot)
    {
        ResetChecks();
        SelectProduction(slot);
        sender.Checked = true;
        MainBtn1Click();
    }

    // AoWProdScreen.pas:250
    public void ActivityPreDraw(CheckBox sender, LockedSurface lockedSurface, int slot)
    {
        UnitShowInfo info = default;
        Rect r = new(ActivityPanel2.AbsoluteLeft + sender.WinLeft, ActivityPanel2.AbsoluteTop + sender.WinTop, ActivityPanel2.AbsoluteLeft + sender.WinLeft + sender.WinWidth, ActivityPanel2.AbsoluteTop + sender.WinTop + sender.WinHeight);
        switch (slot)
        {
            case >= 0 and <= LastUnitSlot:
                Unit? u = Place.ProductionControl.CreateUnitProduction(slot);
                if (u is not null)
                {
                    info.Direction = 3;
                    info.Overlays = UnitOverlayModes.None;
                    info.Animation = 0;
                    info.Frame = 0;
                    info.Looped = false;
                    if (!Place.ProductionControl.UnitProductions[slot].Researched)
                    {
                        ImageDraw.Required(UI.Graphics.CityWindow, index: UIGraphics.CitySlotShadePicture).Show(r.Left + 2, r.Top + 2, lockedSurface);
                        info.Direction = 5;
                        _ = u.Show(r.Left - 4, r.Top, lockedSurface, info);

                        BlendTable lookupTable = GraphicsState.AlphaBlendTable.GetLookupTables(UIGraphics.UnresearchedProductionOpacity);
                        ImageDraw.Required(UI.Graphics.CityWindow, index: UIGraphics.CitySlotShadePicture).ShowBlended(r.Left + 2, r.Top + 2, lockedSurface, table: lookupTable);
                    }
                    else
                    {
                        ImageDraw.Required(UI.Graphics.CityWindow, index: UIGraphics.CitySlotPicture).Show(r.Left + 2, r.Top + 2, lockedSurface);
                        _ = u.Show(r.Left - 4, r.Top, lockedSurface, info);
                    }

                    u.Dispose();
                }
                else
                {
                    ImageDraw.Required(UI.Graphics.CityWindow, index: UIGraphics.EmptyProductionPicture).Show(r.Left + 2, r.Top + 2, lockedSurface);
                }

                break;
            case TradeSlot:
                if (Place.BaseIncome != 0)
                {
                    int activityImage = new Trade(0).ActivityImage(Place);
                    ImageDraw.Required(UI.Graphics.CityWindow, index: activityImage).Show(r.Left + 2, r.Top + 2, lockedSurface);
                }
                else
                {
                    ImageDraw.Required(UI.Graphics.CityWindow, index: UIGraphics.EmptyProductionPicture).Show(r.Left + 2, r.Top + 2, lockedSurface);
                }

                break;
            case RazeSlot:
                ImageDraw.Required(UI.Graphics.CityWindow, index: 46).Show(r.Left + 2, r.Top + 2, lockedSurface);
                break;
            default:
                break;
        }
    }

    // AoWProdScreen.pas:299
    public void MainBtn1Click()
    {
        switch (_mode)
        {
            case PlacePage.Info:
                SetMode(PlacePage.Activity);
                SelectDefaultAction();
                break;
            case PlacePage.Activity:
                switch (_productionIndex)
                {
                    case >= 0 and <= LastUnitSlot:
                        if (Place.ProductionControl.UnitProductions[_productionIndex].Researched)
                        {
                            if (UI.Engine.StrategicMap.WarnUnlessAllowed(Place.CanProduce(_productionIndex, isQueued: false)))
                            {
                                _ = Place.Produce(_productionIndex, isQueued: false);
                                SetMode(PlacePage.Info);
                            }
                        }
                        else
                        {
                            if (UI.Engine.StrategicMap.WarnUnlessAllowed(Place.CanResearch(_productionIndex, isQueued: false)))
                            {
                                _ = Place.Research(_productionIndex, isQueued: false);
                                SetMode(PlacePage.Info);
                            }
                        }

                        break;
                    case TradeSlot:
                        if (UI.Engine.StrategicMap.WarnUnlessAllowed(Place.CanTrade(false)))
                        {
                            _ = Place.Trade(false);
                            SetMode(PlacePage.Info);
                        }

                        break;
                    case RazeSlot:
                        if (UI.Engine.StrategicMap.WarnUnlessAllowed(Place.CanRaze(UI.Engine.StrategicMap.SeatedPlayer)))
                        {
                            _ = Place.Raze(UI.Engine.StrategicMap.SeatedPlayer);
                            Window.Visible = false;
                        }

                        break;
                    default:
                        break;
                }

                break;
            case PlacePage.Queue:
                if (QueueList.Selected != -1)
                {
                    _ = Place.ProductionControl.DeleteProduction(QueueList.Selected);
                }

                break;
            default:
                break;
        }
    }

    // AoWProdScreen.pas:347
    public void MainBtn2Click()
    {
        switch (_mode)
        {
            case PlacePage.Activity:
                switch (_productionIndex)
                {
                    case >= 0 and <= LastUnitSlot:
                        if (Place.ProductionControl.UnitProductions[_productionIndex].Researched)
                        {
                            if (UI.Engine.StrategicMap.WarnUnlessAllowed(Place.CanProduce(_productionIndex, isQueued: true)))
                            {
                                _ = Place.Produce(_productionIndex, isQueued: true);
                            }
                        }
                        else
                        {
                            if (UI.Engine.StrategicMap.WarnUnlessAllowed(Place.CanResearch(_productionIndex, isQueued: true)))
                            {
                                _ = Place.Research(_productionIndex, isQueued: true);
                            }
                        }

                        break;
                    case TradeSlot:
                        if (UI.Engine.StrategicMap.WarnUnlessAllowed(Place.CanTrade(true)))
                        {
                            _ = Place.Trade(true);
                        }

                        break;
                    default:
                        break;
                }

                break;
            case PlacePage.Queue:
                if (_queueIndex == 0)
                {
                    if (UI.Engine.StrategicMap.WarnUnlessAllowed(Place.ProductionControl.RetryProductionExecution()))
                    {
                        SetMode(PlacePage.Info);
                    }
                }

                break;
            case PlacePage.Info:
            default:
                break;
        }
    }

    // AoWProdScreen.pas:383
    public void MainBtn3Click()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (_mode == PlacePage.Info)
        {
            Window.Visible = false;
        }
        else
        {
            SetMode(PlacePage.Info);
        }
    }

    // AoWProdScreen.pas:389
    public void UFaceDraw(UserDrawBox sender, LockedSurface lockedSurface)
    {
        Unit? u = Place.ProductionControl.CreateUnitProduction(_productionIndex);
        if (u is not null)
        {
            Rect r = new(UnitPictureFramePanel.AbsoluteLeft + sender.WinLeft + 2, UnitPictureFramePanel.AbsoluteTop + sender.WinTop + 2, UnitPictureFramePanel.AbsoluteLeft + sender.WinLeft + sender.WinWidth - 4, UnitPictureFramePanel.AbsoluteTop + sender.WinTop + sender.WinHeight - 2);
            u.ShowFace(r, lockedSurface);
            u.Dispose();
        }
    }

    // AoWProdScreen.pas:406
    public void QueueLBChange()
    {
        int count = Place.ProductionControl.Queue.Count;
        if (QueueList.Selected < count && _mode != PlacePage.Info)
        {
            if (QueueList.Selected != -1)
            {
                _queueIndex = QueueList.Selected;
                if (Place.ProductionControl.Queue[_queueIndex].Order is ProduceUnit produce)
                {
                    SelectProduction(produce.Index);
                }
                else
                {
                    SelectProduction(TradeSlot);
                }

                SetMode(PlacePage.Queue);
                QueueList.Selected = _queueIndex;
                MainButton1.Visible = true;
                string delete = UI.Engine.TranslateResourceString(GameText.DeleteText);
                MainButton1.Text = delete;
                if (_queueIndex == 0 && Place.ProductionControl.Status == ProductionControlStatus.Waiting)
                {
                    MainButton2.Visible = true;
                    string execute = UI.Engine.TranslateResourceString(GameText.ExecuteText);
                    MainButton2.Text = execute;
                }
                else
                {
                    MainButton2.Visible = false;
                }

                PreviousButton.Visible = false;
                NextButton.Visible = false;
            }
            else
            {
                SetMode(PlacePage.Activity);
                SelectDefaultAction();
            }
        }
        else
        {
            QueueList.Selected = _mode == PlacePage.Queue ? _queueIndex : -1;
        }
    }

    // AoWProdScreen.pas:439
    public void B4CBUpdate(CheckBox sender, int slot)
    {
        if (slot <= LastUnitSlot)
        {
            UnitProduction? unitProduction = Place.ProductionControl.UnitProductions.GetItemOrNull(slot);
            sender.CaptureInput = unitProduction is not null;
        }
    }

    // AoWProdScreen.pas:445
    public void LoopQueueBoxChange() => Place.ProductionControl.SetLoopQueueTo(LoopQueueCheckBox.Checked);

    // AoWProdScreen.pas:450
    public void CurrentActionImageDraw(Image sender, LockedSurface lockedSurface)
    {
        UnitShowInfo info = default;
        if (Place.ProductionControl.Queue.Count != 0)
        {
            if (Place.ProductionControl.Queue[0].Order.UnitProductionIndex is not null)
            {
                Rect r = new(ActiveActionPanel.AbsoluteLeft + sender.WinLeft, ActiveActionPanel.AbsoluteTop + sender.WinTop, ActiveActionPanel.AbsoluteLeft + sender.WinLeft + sender.WinWidth, ActiveActionPanel.AbsoluteTop + sender.WinTop + sender.WinHeight);
                ProductionPlaceControl productionPlaceControl = Place.ProductionControl;
                if (productionPlaceControl.UnitProductions.GetItemOrNull(productionPlaceControl.Settings.UnitProductionIndex) is not null)
                {
                    Unit? u = Place.ProductionControl.CreateUnitProduction(Place.ProductionControl.Settings.UnitProductionIndex);
                    if (u is not null)
                    {
                        info.Direction = 3;
                        info.Overlays = UnitOverlayModes.None;
                        info.Animation = 0;
                        info.Frame = 0;
                        info.Looped = false;
                        _ = u.Show(r.Left - 12, r.Top - 5, lockedSurface, info);
                        u.Dispose();
                    }
                }
            }
        }
    }

    // AoWProdScreen.pas:483
    public void MapViewDraw(UserDrawBox sender, LockedSurface lockedSurface)
    {
        if (_preview is not null)
        {
            Rect r = new(Window.WinLeft + sender.WinLeft, Window.WinTop + sender.WinTop, Window.WinLeft + sender.WinLeft + sender.WinWidth, Window.WinTop + sender.WinTop + sender.WinHeight);
            int width = r.Right - r.Left;
            int w = width;
            int h = r.Bottom - r.Top;
            int maxPixelX = _preview.MaxPixelX;
            if (_viewX + w + 16 > maxPixelX)
            {
                _viewX = _preview.MaxPixelX - w - 16;
            }

            int maxPixelY = _preview.MaxPixelY;
            if (_viewY + h + 16 > maxPixelY)
            {
                _viewY = _preview.MaxPixelY - h - 16;
            }

            if (_viewX < 16)
            {
                _viewX = 16;
            }

            if (_viewY < 16)
            {
                _viewY = 16;
            }

            LockedSurface viewSurfaceDescription = LockedSurface.CreateFrom(lockedSurface, region: r);
            _preview.SetExplorationEnabled(false);
            _preview.SetFogEnabled(false);
            _ = _preview.SetViewPort(_viewX, _viewY, mapLevel: 0, width, r.Bottom - r.Top);
            _preview.UpdateStaticScene();
            _preview.UpdateDynamicScene();
            _preview.DrawStaticScene(in viewSurfaceDescription);
            _preview.DrawDynamicScene(viewSurfaceDescription);
        }
    }

    // AoWProdScreen.pas:510
    [SuppressMessage("Style", "IDE0010:Populate switch", Justification = "A key this method does not read does nothing.")]
    public void DlgKeyDown(in VirtualKey key, ShiftStates shift)
    {
        switch (key)
        {
            case VirtualKey.Left:
                _viewX -= 16;
                MapView.IsDrawn = false;
                break;
            case VirtualKey.Right:
                _viewX += 16;
                MapView.IsDrawn = false;
                break;
            case VirtualKey.Up:
                _viewY -= 16;
                MapView.IsDrawn = false;
                break;
            case VirtualKey.Down:
                _viewY += 16;
                MapView.IsDrawn = false;
                break;
            case VirtualKey.Escape:
                Window.Visible = false;
                break;
            default:
                break;
        }
    }

    // AoWProdScreen.pas:521
    public void MapViewUpdate()
    {
        CombatMap? preview = _preview;
        preview?.NewFrame();

        MapView.IsDrawn = MapView.IsDrawn && (UI.Engine.StrategicMap.Frame & 1) != 0;
    }

    // AoWProdScreen.pas:530
    public void DlgHide() => ClosePlace();

    // AoWProdScreen.pas:535
    public void UAbilitiesLBMouseDown(MouseButton button, ShiftStates shift, int X, int Y)
    {
        if (button == MouseButton.Right && UnitAbilitiesList.Selected > -1)
        {
            object? objectValue = UnitAbilitiesList.Items.Objects[UnitAbilitiesList.Selected];
            Ability? a = UI.Engine.GamePack.AbilityControl[AbilityId.FromInt32(ObjectToInt(objectValue))];
            if (a is not null)
            {
                UI.InfoBanner.ShowInfo(a.GetName(null), description: a.Description);
            }
        }
    }

    // Debug Mode keeps another player's place open. A missing place still ends the walk (deviations.md section 160).
    private void BindPlaceSubject()
        => Window.HasSubject = () => PlaceOrNull is null || Place.Player == UI.Engine.StrategicMap.SeatedPlayer || UI.Engine.Debug;

    private bool ContinueOwnedWalk()
    {
        BindPlaceSubject();
        if (!Window.ValidateSubject())
        {
            return false;
        }

        StrategicMap map = UI.Engine.StrategicMap;
        Player owner = map.Players[map.SeatedPlayer];
        int start = owner.Structures.FindChildIndex(PlaceOrNull);
        if (start < 0 || owner.Structures.Count == 0)
        {
            Window.Visible = false;
            return false;
        }

        return true;
    }

    // AoWProdScreen.pas:896
    public void PPrevClick()
    {
        if (!ContinueOwnedWalk())
        {
            return;
        }

        StrategicMap strategicMap = UI.Engine.StrategicMap;
        int start = strategicMap.Players[strategicMap.SeatedPlayer].Structures.FindChildIndex(PlaceOrNull);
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
            PlayerStructure? s = getStructureStrategicMap.Players[getStructureStrategicMap.SeatedPlayer].Structures[index];
            if (s is ProductionPlace place && place.MagicSphere == MagicSphere.None)
            {
                index = start + 1;
                ShowPlace(place);
            }

            index += -1;
            if (index < 0)
            {
                StrategicMap getCountStrategicMap = UI.Engine.StrategicMap;
                index = getCountStrategicMap.Players[getCountStrategicMap.SeatedPlayer].Structures.Count - 1;
            }
        }
    }

    // AoWProdScreen.pas:918
    public void PNextClick()
    {
        if (!ContinueOwnedWalk())
        {
            return;
        }

        StrategicMap strategicMap = UI.Engine.StrategicMap;
        int start = strategicMap.Players[strategicMap.SeatedPlayer].Structures.FindChildIndex(PlaceOrNull);
        int index = start + 1;
        StrategicMap engineStrategicMap = UI.Engine.StrategicMap;
        if (index >= engineStrategicMap.Players[engineStrategicMap.SeatedPlayer].Structures.Count)
        {
            index = 0;
        }

        while (index != start)
        {
            StrategicMap getStructureStrategicMap = UI.Engine.StrategicMap;
            PlayerStructure? s = getStructureStrategicMap.Players[getStructureStrategicMap.SeatedPlayer].Structures[index];
            if (s is ProductionPlace place && place.MagicSphere == MagicSphere.None)
            {
                index = start - 1;
                ShowPlace(place);
            }

            index += 1;
            StrategicMap getCountStrategicMap = UI.Engine.StrategicMap;
            if (index >= getCountStrategicMap.Players[getCountStrategicMap.SeatedPlayer].Structures.Count)
            {
                index = 0;
            }
        }
    }

    private static readonly string s_generateExtraPowerText = "Increases the power generated by the node by 25%.";
    private static readonly string s_produceMerchandiseText = "When producing merchandise the income is increased by 25%.";
    private static readonly string s_productionPlaceRazeFormat = "Destroys the %s instantly by burning it to the ground.";
    private static readonly string s_powerFormat = "%s power";

    private static int SphereImage(MagicSphere sphere)
    {
        return sphere switch
        {
            MagicSphere.Life => UIGraphics.LifeSphereButton,
            MagicSphere.Fire => UIGraphics.FireSphereButton,
            MagicSphere.Earth => UIGraphics.EarthSphereButton,
            MagicSphere.Air => UIGraphics.AirSphereButton,
            MagicSphere.Water => UIGraphics.WaterSphereButton,
            MagicSphere.Death => UIGraphics.DeathSphereButton,
            MagicSphere.Cosmos or MagicSphere.Secret or MagicSphere.None or _ => -1,
        };
    }

    /// <summary>What the lower half of the window shows: the place, the six activities, or one entry of the queue.</summary>
    private enum PlacePage
    {
        Info,
        Activity,
        Queue,
    }
}
