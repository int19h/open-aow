using System.Globalization;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.Magic;
using Aow.Game.Magic.Abilities;
using Aow.Game.UI.Controls;
using Aow.Game.Units;
using Aow.Game.World.Movement;
using Aow.Game.World.Structures;
using Aow.Rtl;

namespace Aow.Game.UI.Dialogs;

public sealed partial class ProductionScreen
{
    /// <summary>The activity that the slot offers, or null for a slot that the screen does not have.</summary>
    private PlaceActivity? ActivityOf(int slot) => slot switch
    {
        >= 0 and <= LastUnitSlot => new UnitActivity(this, slot),
        TradeSlot => new TradeActivity(this),
        RazeSlot => new RazeActivity(this),
        _ => null,
    };

    /// <summary>One of the activities that the player picks for a place. The screen asks it for everything that differs.</summary>
    private abstract class PlaceActivity(ProductionScreen screen)
    {
        protected ProductionScreen Screen { get; } = screen;

        /// <summary>Fills the panels and the buttons for the picked activity.</summary>
        public abstract void Show();

        /// <summary>Draws the picture of the slot.</summary>
        public abstract void Draw(in Rect slotRectangle, LockedSurface lockedSurface);

        /// <summary>The first button: the place starts the activity now.</summary>
        public abstract void Start();

        /// <summary>The second button: the activity goes to the end of the queue.</summary>
        public virtual void Enqueue()
        {
        }

        /// <summary>Lets the check box of the slot take the mouse, or not.</summary>
        public virtual void UpdateCheckBox(CheckBox checkBox)
        {
        }
    }

    /// <summary>The place makes the unit of the slot, or installs its production first.</summary>
    private sealed class UnitActivity(ProductionScreen screen, int slot) : PlaceActivity(screen)
    {
        // AoWProdScreen.pas:729
        public override void Show()
        {
            Unit? unit = Screen.Place.ProductionControl.CreateUnitProduction(slot);
            if (unit is not null)
            {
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
                Screen.UnitAbilitiesList.Items.Clear();
                unit.ListAbilities(Screen.UnitAbilitiesList.Items);
                if (Screen.Place.ProductionControl.UnitProductions[slot].Researched)
                {
                    Screen.MainButton1.Visible = true;
                    string produce = Screen.UI.Engine.TranslateResourceString(GameText.ProduceText);
                    Screen.MainButton1.Text = produce;
                    bool isQueueLocked = Screen.Place.ProductionControl.IsQueueLocked();
                    Screen.MainButton2.Visible = !isQueueLocked;
                    string queueText = Screen.UI.Engine.TranslateResourceString(GameText.QueueText);
                    Screen.MainButton2.Text = queueText;
                    string name = unit.GetName();
                    string unitText = AbilityRules.Format(Screen.UI.Engine.TranslateResourceString(GameText.ProduceFormat), arguments: [name]);
                    Screen.UnitLabel.Text = unitText;
                    int unitProductionGold = Screen.Place.ProductionControl.UnitProductionGold(slot);
                    Screen.UnitCostLabel.Text = unitProductionGold.ToString(CultureInfo.InvariantCulture);
                    int unitProductionTime = Screen.Place.ProductionControl.UnitProductionTime(slot);
                    Screen.UnitTurnsLabel.Text = unitProductionTime.ToString(CultureInfo.InvariantCulture);
                }
                else
                {
                    Screen.MainButton1.Visible = true;
                    string install = Screen.UI.Engine.TranslateResourceString(GameText.InstallText);
                    Screen.MainButton1.Text = install;
                    bool isQueueLocked = Screen.Place.ProductionControl.IsQueueLocked();
                    Screen.MainButton2.Visible = !isQueueLocked;
                    string queueText = Screen.UI.Engine.TranslateResourceString(GameText.QueueText);
                    Screen.MainButton2.Text = queueText;
                    string name = unit.GetName();
                    string unitText = AbilityRules.Format(Screen.UI.Engine.TranslateResourceString(GameText.InstallFormat), arguments: [name]);
                    Screen.UnitLabel.Text = unitText;
                    int unitResearchGold = Screen.Place.ProductionControl.UnitResearchGold(slot);
                    Screen.UnitCostLabel.Text = unitResearchGold.ToString(CultureInfo.InvariantCulture);
                    int unitResearchTime = Screen.Place.ProductionControl.UnitResearchTime(slot);
                    Screen.UnitTurnsLabel.Text = unitResearchTime.ToString(CultureInfo.InvariantCulture);
                }

                Screen.PreviousButton.Visible = !Screen.MainButton2.Visible;
                Screen.NextButton.Visible = !Screen.MainButton2.Visible;
                unit.Dispose();
            }
            else
            {
                Screen.UnitPanel.Visible = false;
            }
        }

        // AoWProdScreen.pas:250
        public override void Draw(in Rect slotRectangle, LockedSurface lockedSurface)
        {
            UnitShowInfo info = default;
            Unit? unit = Screen.Place.ProductionControl.CreateUnitProduction(slot);
            if (unit is not null)
            {
                info.Direction = 3;
                info.Overlays = UnitOverlayModes.None;
                info.Animation = 0;
                info.Frame = 0;
                info.Looped = false;
                if (!Screen.Place.ProductionControl.UnitProductions[slot].Researched)
                {
                    ImageDraw.Required(Screen.UI.Graphics.CityWindow, index: UIGraphics.CitySlotShadePicture).Show(slotRectangle.Left + 2, slotRectangle.Top + 2, lockedSurface);
                    info.Direction = 5;
                    _ = unit.Show(slotRectangle.Left - UIGraphics.CitySlotUnitShift, slotRectangle.Top, lockedSurface, info);

                    BlendTable lookupTable = GraphicsState.AlphaBlendTable.GetLookupTables(UIGraphics.UnresearchedProductionOpacity);
                    ImageDraw.Required(Screen.UI.Graphics.CityWindow, index: UIGraphics.CitySlotShadePicture).ShowBlended(slotRectangle.Left + 2, slotRectangle.Top + 2, lockedSurface, table: lookupTable);
                }
                else
                {
                    ImageDraw.Required(Screen.UI.Graphics.CityWindow, index: UIGraphics.CitySlotPicture).Show(slotRectangle.Left + 2, slotRectangle.Top + 2, lockedSurface);
                    _ = unit.Show(slotRectangle.Left - UIGraphics.CitySlotUnitShift, slotRectangle.Top, lockedSurface, info);
                }

                unit.Dispose();
            }
            else
            {
                ImageDraw.Required(Screen.UI.Graphics.CityWindow, index: UIGraphics.EmptyProductionPicture).Show(slotRectangle.Left + 2, slotRectangle.Top + 2, lockedSurface);
            }
        }

        // AoWProdScreen.pas:299
        public override void Start()
        {
            if (Screen.Place.ProductionControl.UnitProductions[slot].Researched)
            {
                if (Screen.UI.Engine.StrategicMap.WarnUnlessAllowed(Screen.Place.CanProduce(slot, isQueued: false)))
                {
                    _ = Screen.Place.Produce(slot, isQueued: false);
                    Screen.SetMode(PlacePage.Info);
                }
            }
            else
            {
                if (Screen.UI.Engine.StrategicMap.WarnUnlessAllowed(Screen.Place.CanResearch(slot, isQueued: false)))
                {
                    _ = Screen.Place.Research(slot, isQueued: false);
                    Screen.SetMode(PlacePage.Info);
                }
            }
        }

        // AoWProdScreen.pas:347
        public override void Enqueue()
        {
            if (Screen.Place.ProductionControl.UnitProductions[slot].Researched)
            {
                if (Screen.UI.Engine.StrategicMap.WarnUnlessAllowed(Screen.Place.CanProduce(slot, isQueued: true)))
                {
                    _ = Screen.Place.Produce(slot, isQueued: true);
                }
            }
            else
            {
                if (Screen.UI.Engine.StrategicMap.WarnUnlessAllowed(Screen.Place.CanResearch(slot, isQueued: true)))
                {
                    _ = Screen.Place.Research(slot, isQueued: true);
                }
            }
        }

        // AoWProdScreen.pas:439
        public override void UpdateCheckBox(CheckBox checkBox)
        {
            UnitProduction? unitProduction = Screen.Place.ProductionControl.UnitProductions.GetItemOrNull(slot);
            checkBox.CaptureInput = unitProduction is not null;
        }
    }

    /// <summary>The place sells goods, and a power node gives more power.</summary>
    private sealed class TradeActivity(ProductionScreen screen) : PlaceActivity(screen)
    {
        // AoWProdScreen.pas:729
        public override void Show()
        {
            Screen.MainButton1.Visible = true;
            string productionName = new Trade(0).Name(Screen.Place.ProductionControl);
            Screen.MainButton1.Text = productionName;
            bool isQueueLocked = Screen.Place.ProductionControl.IsQueueLocked();
            Screen.MainButton2.Visible = !isQueueLocked;
            string queueText = Screen.UI.Engine.TranslateResourceString(GameText.QueueText);
            Screen.MainButton2.Text = queueText;
            Screen.PreviousButton.Visible = !Screen.MainButton2.Visible;
            Screen.NextButton.Visible = !Screen.MainButton2.Visible;
            if (Screen.Place.MagicSphere == MagicSphere.None)
            {
                string produceMerchandiseText = Screen.UI.Engine.TranslateResourceString(s_produceMerchandiseText);
                Screen.UpgradeMemo.Items.Text = produceMerchandiseText;
            }
            else
            {
                string generateExtraPowerText = Screen.UI.Engine.TranslateResourceString(s_generateExtraPowerText);
                Screen.UpgradeMemo.Items.Text = generateExtraPowerText;
            }

            Screen.UpgradePanel.Visible = true;
            Screen.UpgradePicture.CurrentImage = Screen.Place.MagicSphere != MagicSphere.None ? 28 : 27;

            Screen.UpgradeLabel.Text = Screen.MainButton1.Text;
        }

        // AoWProdScreen.pas:250
        public override void Draw(in Rect slotRectangle, LockedSurface lockedSurface)
        {
            if (Screen.Place.BaseIncome != 0)
            {
                int activityImage = new Trade(0).ActivityImage(Screen.Place);
                ImageDraw.Required(Screen.UI.Graphics.CityWindow, index: activityImage).Show(slotRectangle.Left + 2, slotRectangle.Top + 2, lockedSurface);
            }
            else
            {
                ImageDraw.Required(Screen.UI.Graphics.CityWindow, index: UIGraphics.EmptyProductionPicture).Show(slotRectangle.Left + 2, slotRectangle.Top + 2, lockedSurface);
            }
        }

        // AoWProdScreen.pas:299
        public override void Start()
        {
            if (Screen.UI.Engine.StrategicMap.WarnUnlessAllowed(Screen.Place.CanTrade(false)))
            {
                _ = Screen.Place.Trade(false);
                Screen.SetMode(PlacePage.Info);
            }
        }

        // AoWProdScreen.pas:347
        public override void Enqueue()
        {
            if (Screen.UI.Engine.StrategicMap.WarnUnlessAllowed(Screen.Place.CanTrade(true)))
            {
                _ = Screen.Place.Trade(true);
            }
        }
    }

    /// <summary>The player burns the place down. This has no place in the queue.</summary>
    private sealed class RazeActivity(ProductionScreen screen) : PlaceActivity(screen)
    {
        // AoWProdScreen.pas:729
        public override void Show()
        {
            Screen.MainButton1.Visible = true;
            string raze = Screen.UI.Engine.TranslateResourceString(GameText.RazeText);
            Screen.MainButton1.Text = $"{raze}!";
            Screen.PreviousButton.Visible = false;
            Screen.NextButton.Visible = false;
            string placeName = Screen.Place.GetName();
            string razeDescription = AbilityRules.Format(Screen.UI.Engine.TranslateResourceString(s_productionPlaceRazeFormat), arguments: [placeName]);
            Screen.UpgradeMemo.Items.Text = razeDescription;
            Screen.UpgradePanel.Visible = true;
            Screen.UpgradePicture.CurrentImage = 26;
            string razeText = Screen.UI.Engine.TranslateResourceString(GameText.RazeText);
            Screen.UpgradeLabel.Text = razeText;
        }

        // AoWProdScreen.pas:250
        public override void Draw(in Rect slotRectangle, LockedSurface lockedSurface)
            => ImageDraw.Required(Screen.UI.Graphics.CityWindow, index: UIGraphics.RazePicture).Show(slotRectangle.Left + 2, slotRectangle.Top + 2, lockedSurface);

        // AoWProdScreen.pas:299
        public override void Start()
        {
            if (Screen.UI.Engine.StrategicMap.WarnUnlessAllowed(Screen.Place.CanRaze(Screen.UI.Engine.StrategicMap.SeatedPlayer)))
            {
                _ = Screen.Place.Raze(Screen.UI.Engine.StrategicMap.SeatedPlayer);
                Screen.Window.Visible = false;
            }
        }
    }
}
