using System.Globalization;
using Aow.Game.Combat;
using Aow.Game.Magic.Abilities;
using Aow.Game.UI.Controls;
using Aow.Game.Units;
using Aow.Game.World.Movement;
using Aow.Game.World.Structures;
using Aow.Rtl.Host;

namespace Aow.Game.UI.Dialogs;

public sealed partial class CityScreen
{
    /// <summary>The activity of the action, or null when nothing is picked.</summary>
    private CityActivity? ActivityOf(CityAction action) => action switch
    {
        CityAction.Trade => new TradeActivity(this),
        CityAction.Upgrade => new UpgradeActivity(this),
        CityAction.Fortify => new FortifyActivity(this),
        CityAction.Migrate => new MigrateActivity(this),
        CityAction.Loot => new LootActivity(this),
        CityAction.Raze => new RazeActivity(this),
        CityAction.Research => new ResearchActivity(this),
        CityAction.Produce => new ProduceActivity(this),
        CityAction.None or _ => null,
    };

    /// <summary>One of the activities that the player picks for a city. The screen asks it for everything that differs.</summary>
    private abstract class CityActivity(CityScreen screen)
    {
        protected CityScreen Screen { get; } = screen;

        /// <summary>Fills the panels and the buttons for the picked activity. The screen has hidden them before.</summary>
        public abstract void Show(bool rebuilding);

        /// <summary>The first button: the city starts the activity now.</summary>
        public abstract void Start();

        /// <summary>The second button: the activity goes to the end of the queue. Some activities have no place in it.</summary>
        public virtual void Enqueue()
        {
        }
    }

    /// <summary>An activity with a slot of its own below the units.</summary>
    private abstract class SlotActivity(CityScreen screen) : CityActivity(screen)
    {
        /// <summary>The cell of the city window that the slot draws.</summary>
        public abstract int Picture { get; }
    }

    /// <summary>The city sells goods.</summary>
    private sealed class TradeActivity(CityScreen screen) : SlotActivity(screen)
    {
        // The order that names the picture of the slot.
        private static readonly Trade s_order = new(0);

        public override int Picture => s_order.ActivityImage(Screen.City);

        // AoWCityScreen.pas:972
        public override void Show(bool rebuilding)
        {
            Screen.CityButton1.Visible = true;
            string produceMerchandise = Screen.UI.Engine.TranslateResourceString(GameText.ProduceMerchandiseText);
            Screen.CityButton1.Text = produceMerchandise;
            bool queueLocked = Screen.City.Production.IsQueueLocked();
            Screen.CityButton2.Visible = !queueLocked;
            string queue = Screen.UI.Engine.TranslateResourceString(GameText.QueueText);
            Screen.CityButton2.Text = queue;
            string cityTrade = Screen.UI.Engine.TranslateResourceString(s_cityTradeText);
            Screen.UpgradeMemo.Items.Text = cityTrade;
            Screen.UpgradePanel.Visible = true;
            Screen.UpgradePicture.CurrentImage = 20;
            string produceMerchandiseText = Screen.UI.Engine.TranslateResourceString(GameText.ProduceMerchandiseText);
            Screen.UpgradeLabel.Text = produceMerchandiseText;
        }

        // AoWCityScreen.pas:354
        public override void Start()
        {
            if (Screen.UI.Engine.StrategicMap.WarnUnlessAllowed(Screen.City.CanTrade(false)))
            {
                _ = Screen.City.Trade(false);
                Screen.SetMode(CityPage.Info);
            }
        }

        // AoWCityScreen.pas:437
        public override void Enqueue()
        {
            if (Screen.UI.Engine.StrategicMap.WarnUnlessAllowed(Screen.City.CanTrade(true)))
            {
                _ = Screen.City.Trade(true);
            }
        }
    }

    /// <summary>The city grows by one level.</summary>
    private sealed class UpgradeActivity(CityScreen screen) : SlotActivity(screen)
    {
        // The order that names the picture of the slot.
        private static readonly Upgrade s_order = new();

        public override int Picture => s_order.ActivityImage(Screen.City);

        // AoWCityScreen.pas:972
        public override void Show(bool rebuilding)
        {
            Screen.CityButton1.Visible = true;
            string upgrade = Screen.UI.Engine.TranslateResourceString(GameText.UpgradeText);
            Screen.CityButton1.Text = upgrade;
            bool queueLocked = Screen.City.Production.IsQueueLocked();
            Screen.CityButton2.Visible = !queueLocked;
            string queueText = Screen.UI.Engine.TranslateResourceString(GameText.QueueText);
            Screen.CityButton2.Text = queueText;
            string cityUpgrade = Screen.UI.Engine.TranslateResourceString(s_cityUpgradeText);
            Screen.UpgradeMemo.Items.Text = cityUpgrade;
            Screen.UpgradePanel.Visible = true;
            Screen.UpgradePicture.CurrentImage = 23;
            int upgradeCost = Screen.City.UpgradeCost();
            Screen.UpgradeCostLabel.Text = upgradeCost.ToString(CultureInfo.InvariantCulture);
            int upgradeTime = Screen.City.UpgradeTime();
            Screen.UpgradeTurnsLabel.Text = upgradeTime.ToString(CultureInfo.InvariantCulture);
            string upgradeText = Screen.UI.Engine.TranslateResourceString(GameText.UpgradeText);
            Screen.UpgradeLabel.Text = upgradeText;
            string raceNamesPlural = Screen.UI.Engine.TranslateResourceString(GameTables.RaceNamesPluralTexts[Screen.City.Race]);
            string relationText = AbilityRules.Format(Screen.UI.Engine.TranslateResourceString(s_relationPlusFormat), arguments: [raceNamesPlural, 5]);
            Screen.UpgradeInfoLabel.Text = relationText;
        }

        // AoWCityScreen.pas:354
        public override void Start()
        {
            if (Screen.UI.Engine.StrategicMap.WarnUnlessAllowed(Screen.City.CanUpgrade(false)))
            {
                _ = Screen.City.Upgrade(false);
                Screen.SetMode(CityPage.Info);
            }
        }

        // AoWCityScreen.pas:437
        public override void Enqueue()
        {
            if (Screen.UI.Engine.StrategicMap.WarnUnlessAllowed(Screen.City.CanUpgrade(true)))
            {
                _ = Screen.City.Upgrade(true);
            }
        }
    }

    /// <summary>The city builds a wall, or a stronger one.</summary>
    private sealed class FortifyActivity(CityScreen screen) : SlotActivity(screen)
    {
        // The order that names the picture of the slot.
        private static readonly Fortify s_order = new();

        public override int Picture => s_order.ActivityImage(Screen.City);

        // AoWCityScreen.pas:972
        public override void Show(bool rebuilding)
        {
            Screen.CityButton1.Visible = true;
            string fortify = Screen.UI.Engine.TranslateResourceString(GameText.FortifyText);
            Screen.CityButton1.Text = fortify;
            bool queueLocked = Screen.City.Production.IsQueueLocked();
            Screen.CityButton2.Visible = !queueLocked;
            string queue = Screen.UI.Engine.TranslateResourceString(GameText.QueueText);
            Screen.CityButton2.Text = queue;
            string cityFortify = Screen.UI.Engine.TranslateResourceString(s_cityFortifyText);
            Screen.UpgradeMemo.Items.Text = cityFortify;
            Screen.UpgradePanel.Visible = true;
            Screen.UpgradePicture.CurrentImage = Screen.City.WallType == (int)WallType.None ? 21 : 22;

            if (Screen.City.FortifyCost() is { } fortifyCost && fortifyCost > 0)
            {
                Screen.UpgradeCostLabel.Text = fortifyCost.ToString(CultureInfo.InvariantCulture);
                int fortifyTime = Screen.City.FortifyTime();
                Screen.UpgradeTurnsLabel.Text = fortifyTime.ToString(CultureInfo.InvariantCulture);
            }
            else
            {
                Screen.UpgradeCostLabel.Text = "-";
                Screen.UpgradeTurnsLabel.Text = "-";
            }

            string fortifyText = Screen.UI.Engine.TranslateResourceString(GameText.FortifyText);
            Screen.UpgradeLabel.Text = fortifyText;
            string raceNames = Screen.UI.Engine.TranslateResourceString(GameTables.RaceNames[Screen.City.Race]);
            string relationText = AbilityRules.Format(Screen.UI.Engine.TranslateResourceString(s_relationPlusFormat), arguments: [raceNames, 5]);
            Screen.UpgradeInfoLabel.Text = relationText;
        }

        // AoWCityScreen.pas:354
        public override void Start()
        {
            if (Screen.UI.Engine.StrategicMap.WarnUnlessAllowed(Screen.City.CanFortify(false)))
            {
                _ = Screen.City.Fortify(false);
                Screen.SetMode(CityPage.Info);
            }
        }

        // AoWCityScreen.pas:437
        public override void Enqueue()
        {
            if (Screen.UI.Engine.StrategicMap.WarnUnlessAllowed(Screen.City.CanFortify(true)))
            {
                _ = Screen.City.Fortify(true);
            }
        }
    }

    /// <summary>The city takes another race. The list below the slots names the races.</summary>
    private sealed class MigrateActivity(CityScreen screen) : SlotActivity(screen)
    {
        // The order that names the picture of the slot.
        private static readonly Migrate s_order = new(0);

        public override int Picture => s_order.ActivityImage(Screen.City);

        // AoWCityScreen.pas:972
        public override void Show(bool rebuilding)
        {
            Screen.MigratePanel.Visible = true;
            if (rebuilding && !GateSwitches.EmulateOriginalBugs)
            {
                bool inView = HeldRow.IsInView(index: Screen.MigrationRaceList.Selected, list: Screen.MigrationRaceList);
                int index = Screen._heldMigrationRace is null
                    ? -1
                    : HeldRow.IndexOf(Screen.MigrationRaceList.Items, holds: item => item is MigrationItem migration && migration.Race == Screen._heldMigrationRace);
                Screen.SelectMigration(index);
                HeldRow.Show(index, bar: Screen.MigrationScrollBar, list: Screen.MigrationRaceList, intoView: inView, linked: [Screen.MigrationTurnsList, Screen.MigrationRelationList]);
            }
            else
            {
                Screen.SelectMigration(0);
            }
        }

        // AoWCityScreen.pas:354
        public override void Start()
        {
            // Every row of the list holds its race.
            int race = Screen.MigrationRaceList.Items.Objects[Screen.MigrationRaceList.Selected]!.Race;
            if (Screen.City.CanMigrate(race).IsAllowed)
            {
                Screen.UI.Engine.StrategicMap.TutorialControl.ShowMessage(66, immediate: true, onceOnly: true);
                _ = Screen.City.Migrate(race);
                Screen.SetMode(CityPage.Info);
            }
        }
    }

    /// <summary>The city is plundered.</summary>
    private sealed class LootActivity(CityScreen screen) : SlotActivity(screen)
    {
        // The order that names the picture of the slot.
        private static readonly Loot s_order = new();

        public override int Picture => s_order.ActivityImage(Screen.City);

        // AoWCityScreen.pas:972
        public override void Show(bool rebuilding)
        {
            Screen.CityButton1.Visible = true;
            string loot = Screen.UI.Engine.TranslateResourceString(GameText.LootText);
            Screen.CityButton1.Text = loot;
            string cityLoot = Screen.UI.Engine.TranslateResourceString(s_cityLootText);
            Screen.UpgradeMemo.Items.Text = cityLoot;
            Screen.UpgradePanel.Visible = true;
            Screen.UpgradePicture.CurrentImage = 25;
            string lootText = Screen.UI.Engine.TranslateResourceString(GameText.LootText);
            Screen.UpgradeLabel.Text = lootText;
            string raceNames = Screen.UI.Engine.TranslateResourceString(GameTables.RaceNames[Screen.City.Race]);
            string relationText = AbilityRules.Format(Screen.UI.Engine.TranslateResourceString(s_relationMinusFormat), arguments: [raceNames, -30]);
            Screen.UpgradeInfoLabel.Text = relationText;
        }

        // AoWCityScreen.pas:354
        public override void Start()
        {
            if (Screen.UI.Engine.StrategicMap.WarnUnlessAllowed(Screen.City.CanLoot()))
            {
                _ = Screen.City.Loot();
                Screen.SetMode(CityPage.Info);
            }
        }
    }

    /// <summary>The player burns the city down.</summary>
    private sealed class RazeActivity(CityScreen screen) : SlotActivity(screen)
    {
        // No order razes a city, so no order names the picture.
        public override int Picture => UIGraphics.RazePicture;

        // AoWCityScreen.pas:972
        public override void Show(bool rebuilding)
        {
            Screen.CityButton1.Visible = true;
            string raze = Screen.UI.Engine.TranslateResourceString(GameText.RazeText);
            Screen.CityButton1.Text = $"{raze}!";
            string cityRaze = Screen.UI.Engine.TranslateResourceString(s_cityRazeText);
            Screen.UpgradeMemo.Items.Text = cityRaze;
            Screen.UpgradePanel.Visible = true;
            Screen.UpgradePicture.CurrentImage = 26;
            string razeText = Screen.UI.Engine.TranslateResourceString(GameText.RazeText);
            Screen.UpgradeLabel.Text = razeText;
            string raceNames = Screen.UI.Engine.TranslateResourceString(GameTables.RaceNames[Screen.City.Race]);
            string relationText = AbilityRules.Format(Screen.UI.Engine.TranslateResourceString(s_relationMinusFormat), arguments: [raceNames, -30]);
            Screen.UpgradeInfoLabel.Text = relationText;
        }

        // AoWCityScreen.pas:354
        public override void Start()
        {
            if (Screen.UI.Engine.StrategicMap.WarnUnlessAllowed(Screen.City.CanRaze(Screen.UI.Engine.StrategicMap.SeatedPlayer)))
            {
                _ = Screen.City.Raze(Screen.UI.Engine.StrategicMap.SeatedPlayer);
                Screen.Window.Visible = false;
            }
        }
    }

    /// <summary>The unit of the picked production slot. The two activities differ in the price and in the order.</summary>
    private abstract class UnitActivity(CityScreen screen) : CityActivity(screen)
    {
        // AoWCityScreen.pas:972
        public sealed override void Show(bool rebuilding)
        {
            // SelectProduction chose a slot that holds a unit. A migration that ends while the screen is open can shorten the list (#636).
            Unit unit = Screen.City.Production.CreateUnitProduction(Screen._productionIndex)!;
            Screen.UnitPanel.Visible = true;
            int attack = unit.GetAttack();
            Screen.UnitAttackLabel.Text = attack.ToString(CultureInfo.InvariantCulture);
            int defense = unit.GetDefense();
            Screen.UnitDefenseLabel.Text = defense.ToString(CultureInfo.InvariantCulture);
            int resistance = unit.GetResistance();
            Screen.UnitResistanceLabel.Text = resistance.ToString(CultureInfo.InvariantCulture);
            int damage = unit.GetDamage();
            Screen.UnitDamageLabel.Text = damage.ToString(CultureInfo.InvariantCulture);
            int hits = unit.Hits;
            Screen.UnitHitsLabel.Text = hits.ToString(CultureInfo.InvariantCulture);
            int moves = unit.Moves;
            Screen.UnitMovesLabel.Text = moves.ToString(CultureInfo.InvariantCulture);
            MoveTypes moveTypes = unit.MoveTypes;
            int moveIconIndex = Screen.UI.General.MoveTypesToInt32(moveTypes);
            Screen.UnitMovesIcon.CurrentImage = moveIconIndex;
            Units.Alignment alignment = unit.GetAlignment();
            string alignmentText = Screen.UI.Engine.TranslateResourceString(GameText.AlignmentTexts[(int)alignment]);
            string alignmentLine = AbilityRules.Format(Screen.UI.Engine.TranslateResourceString(GameText.AlignmentFormat), arguments: [alignmentText]);
            Screen.UnitAlignmentLabel.Text = alignmentLine;
            int unitLevel = unit.UnitLevel;
            string levelText = AbilityRules.Format(Screen.UI.Engine.TranslateResourceString(GameText.LevelFormat), arguments: [unitLevel.ToString(CultureInfo.InvariantCulture)]);
            int upkeep = unit.GetUpkeep();
            string upkeepText = AbilityRules.Format(Screen.UI.Engine.TranslateResourceString(GameText.UpkeepFormat), arguments: [upkeep]);
            Screen.UnitLevelLabel.Text = $"{levelText} / {upkeepText}";
            if (Screen.UI.Engine.Debug)
            {
                int unitIndexAIPriority = RosterTables.GetUnitIndexAIPriority(unit.UnitResource.UnitResourceIndex(), Screen.City.Player, relation: 0, engine: Screen.UI.Engine) ?? RosterTables.NoPriority;
                Screen.UI.Engine.StrategicMap.ShowMessage($"AI Prio:{unitIndexAIPriority.ToString(CultureInfo.InvariantCulture)}");
            }

            Screen.UnitAbilitiesList.Items.Clear();
            unit.ListAbilities(Screen.UnitAbilitiesList.Items);
            ShowOrder(unit);

            unit.Dispose();
        }

        /// <summary>Shows the two buttons, the title, the price and the turns.</summary>
        protected abstract void ShowOrder(Unit unit);
    }

    /// <summary>The city makes the unit.</summary>
    private sealed class ProduceActivity(CityScreen screen) : UnitActivity(screen)
    {
        // AoWCityScreen.pas:972
        protected override void ShowOrder(Unit unit)
        {
            Screen.CityButton1.Visible = true;
            string produce = Screen.UI.Engine.TranslateResourceString(GameText.ProduceText);
            Screen.CityButton1.Text = produce;
            bool queueLocked = Screen.City.Production.IsQueueLocked();
            Screen.CityButton2.Visible = !queueLocked;
            string queue = Screen.UI.Engine.TranslateResourceString(GameText.QueueText);
            Screen.CityButton2.Text = queue;
            string name = unit.GetName();
            string unitText = AbilityRules.Format(Screen.UI.Engine.TranslateResourceString(GameText.ProduceFormat), arguments: [name]);
            Screen.UnitLabel.Text = unitText;
            int unitProductionGold = Screen.City.Production.UnitProductionGold(Screen._productionIndex);
            Screen.UnitCostLabel.Text = unitProductionGold.ToString(CultureInfo.InvariantCulture);
            int unitProductionTime = Screen.City.Production.UnitProductionTime(Screen._productionIndex);
            Screen.UnitTurnsLabel.Text = unitProductionTime.ToString(CultureInfo.InvariantCulture);
        }

        // AoWCityScreen.pas:354
        public override void Start()
        {
            if (Screen.UI.Engine.StrategicMap.WarnUnlessAllowed(Screen.City.CanProduce(Screen._productionIndex, queue: false)))
            {
                Screen.UI.Engine.StrategicMap.TutorialControl.ShowMessage(59, immediate: true, onceOnly: true);
                _ = Screen.City.Produce(Screen._productionIndex, queue: false);
                Screen.SetMode(CityPage.Info);
            }
        }

        // AoWCityScreen.pas:437
        public override void Enqueue()
        {
            if (Screen.UI.Engine.StrategicMap.WarnUnlessAllowed(Screen.City.CanProduce(Screen._productionIndex, queue: true)))
            {
                _ = Screen.City.Produce(Screen._productionIndex, queue: true);
            }
        }
    }

    /// <summary>The city installs the production of the unit.</summary>
    private sealed class ResearchActivity(CityScreen screen) : UnitActivity(screen)
    {
        // AoWCityScreen.pas:972
        protected override void ShowOrder(Unit unit)
        {
            Screen.CityButton1.Visible = true;
            string install = Screen.UI.Engine.TranslateResourceString(GameText.InstallText);
            Screen.CityButton1.Text = install;
            bool queueLocked = Screen.City.Production.IsQueueLocked();
            Screen.CityButton2.Visible = !queueLocked;
            string queue = Screen.UI.Engine.TranslateResourceString(GameText.QueueText);
            Screen.CityButton2.Text = queue;
            string name = unit.GetName();
            string unitText = AbilityRules.Format(Screen.UI.Engine.TranslateResourceString(GameText.InstallFormat), arguments: [name]);
            Screen.UnitLabel.Text = unitText;
            int unitResearchGold = Screen.City.Production.UnitResearchGold(Screen._productionIndex);
            Screen.UnitCostLabel.Text = unitResearchGold.ToString(CultureInfo.InvariantCulture);
            int unitResearchTime = Screen.City.Production.UnitResearchTime(Screen._productionIndex);
            Screen.UnitTurnsLabel.Text = unitResearchTime.ToString(CultureInfo.InvariantCulture);
        }

        // AoWCityScreen.pas:354
        public override void Start()
        {
            if (Screen.UI.Engine.StrategicMap.WarnUnlessAllowed(Screen.City.CanResearch(Screen._productionIndex, queue: false)))
            {
                _ = Screen.City.Research(Screen._productionIndex, queue: false);
                Screen.SetMode(CityPage.Info);
            }
        }

        // AoWCityScreen.pas:437
        public override void Enqueue()
        {
            if (Screen.UI.Engine.StrategicMap.WarnUnlessAllowed(Screen.City.CanResearch(Screen._productionIndex, queue: true)))
            {
                _ = Screen.City.Research(Screen._productionIndex, queue: true);
            }
        }
    }
}
