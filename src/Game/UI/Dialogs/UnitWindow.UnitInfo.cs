using System.Globalization;
using Aow.Engine.Nodes;
using Aow.Game.Magic;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Rtl;

namespace Aow.Game.UI.Dialogs;

public sealed partial class UnitWindow
{
    public void ShowUnit()
    {
        if (UI.General.SelectedUnit is not null)
        {
            UI.General.BuildAbilities();
            Troop selectedUnit = UI.General.SelectedUnit;
            if (selectedUnit is not null && UI.Engine.StrategicMap.SeatedPlayer == selectedUnit.Player)
            {
                UI.Engine.StrategicMap.TutorialControl.ShowMessage(64, immediate: true, onceOnly: true);
            }

            Hero? selectedHero = selectedUnit is Hero heroUnit ? heroUnit : null;

            if (UI.Engine.CombatMapOrNull is null && UI.General.UnitList is not null && UI.General.IndexOfUnit(selectedUnit) > -1 && UI.General.SelectedUnits[1] > -1)
            {
                UI.UnitWindow.PreviousUnitButton.Visible = true;
                UI.UnitWindow.NextUnitButton.Visible = true;
            }
            else
            {
                UI.UnitWindow.PreviousUnitButton.Visible = false;
                UI.UnitWindow.NextUnitButton.Visible = false;
            }

            UI.UnitWindow.ManaLabel.Visible = false;
            UI.UnitWindow.ManaIcon.Visible = false;
            UI.UnitWindow.UnitTabs.Items.Clear();
            string abilities = UI.Engine.TranslateResourceString(s_abilitiesText);
            _ = UI.UnitWindow.UnitTabs.Items.Add(abilities);
            string info = UI.Engine.TranslateResourceString(s_infoText);
            _ = UI.UnitWindow.UnitTabs.Items.Add(info);
            // The method shows the unit that it tests first.
            if (selectedUnit!.GetRace() > -1)
            {
                int race = selectedUnit.GetRace();
                string raceNames = UI.Engine.TranslateResourceString(GameTables.RaceNames[race]);
                UI.UnitWindow.TypeValueLabel.Text = raceNames;
                UI.UnitWindow.RelationIcon.Visible = true;
                int uRace = selectedUnit.GetRace();
                StrategicMap strategicMap = UI.Engine.StrategicMap;
                Status playerRelation = strategicMap.Races.GetRace(uRace).GetPlayerRelation(strategicMap.SeatedPlayer);
                UI.UnitWindow.RelationIcon.CurrentImage = (int)playerRelation + 11;
                int race2 = selectedUnit.GetRace();
                Status playerRelation2 = strategicMap.Races.GetRace(race2).GetPlayerRelation(strategicMap.SeatedPlayer);
                string status = UI.Engine.TranslateResourceString(GameTables.StatusTexts[(int)playerRelation2]);
                UI.UnitWindow.RelationValueLabel.Text = status;
            }
            else
            {
                UI.UnitWindow.TypeValueLabel.Text = "";
                UI.UnitWindow.RelationIcon.Visible = false;
                string none = UI.Engine.TranslateResourceString(s_noneText);
                UI.UnitWindow.RelationValueLabel.Text = none;
            }

            StrategicMap engineStrategicMap = UI.Engine.StrategicMap;
            if (engineStrategicMap.SeatedPlayer == selectedUnit.Player && selectedUnit is not Leader && engineStrategicMap.CombatMap is null)
            {
                UI.UnitWindow.DisbandButton.Visible = true;
                UI.UnitWindow.BottomCloseButton.Alignment.AlignWidth = AlignWidth.Left;
            }
            else
            {
                UI.UnitWindow.DisbandButton.Visible = false;
                UI.UnitWindow.BottomCloseButton.Alignment.AlignWidth = AlignWidth.Center;
            }

            UI.UnitWindow.BottomCloseButton.Aligned = false;
            switch (selectedUnit.GetUnitType())
            {
                case UnitType.Creature:
                    string creature = UI.Engine.TranslateResourceString(s_creatureText);
                    UI.UnitWindow.TypeValueLabel.Text = $"{UI.UnitWindow.TypeValueLabel.Text} {creature}";
                    UI.UnitWindow.TypeIcon.CurrentImage = 21;
                    break;
                case UnitType.Machine:
                    string machine = UI.Engine.TranslateResourceString(s_machineText);
                    UI.UnitWindow.TypeValueLabel.Text = $"{UI.UnitWindow.TypeValueLabel.Text} {machine}";
                    UI.UnitWindow.TypeIcon.CurrentImage = 22;
                    break;
                case UnitType.Humanoid:
                default:
                    if (selectedHero is null)
                    {
                        string unit = UI.Engine.TranslateResourceString(s_unitText);
                        UI.UnitWindow.TypeValueLabel.Text = $"{UI.UnitWindow.TypeValueLabel.Text} {unit}";
                    }
                    else
                    {
                        if (selectedHero is Leader)
                        {
                            string leader = UI.Engine.TranslateResourceString(s_leaderText);
                            UI.UnitWindow.TypeValueLabel.Text = $"{UI.UnitWindow.TypeValueLabel.Text} {leader}";
                        }
                        else
                        {
                            string hero = UI.Engine.TranslateResourceString(s_heroText);
                            UI.UnitWindow.TypeValueLabel.Text = $"{UI.UnitWindow.TypeValueLabel.Text} {hero}";
                        }
                    }

                    UI.UnitWindow.TypeIcon.CurrentImage = 23;
                    break;
            }

            if (selectedHero is null)
            {
                string level = UI.Engine.TranslateResourceString(s_levelText);
                int unitLevel = selectedUnit.UnitLevel;
                UI.UnitWindow.LevelLabel.Text = $"{level} {unitLevel.ToString(CultureInfo.InvariantCulture)}";
                UI.UnitWindow.InfoLeaderPanel.Visible = false;
                UI.UnitWindow.InfoTextPanel.Visible = true;
                DelphiStringCollection? description = selectedUnit.Description;
                UI.UnitWindow.InfoMemo.Items.Assign(description);
                UI.UnitWindow.InfoScrollBar.Position = 0;
                string name = selectedUnit.GetName();
                UI.UnitWindow.UnitNameLabel.Text = name;
            }
            else
            {
                // A dead hero has no player. The original reads the leader of player -1 here and faults.
                if (selectedHero.Player is null || selectedHero.Player == PlayerId.Independent)
                {
                    UI.UnitWindow.SpherePanel.Visible = false;
                    string noLeader = UI.Engine.TranslateResourceString(s_noLeaderText);
                    UI.UnitWindow.SphereLabel.Text = noLeader;
                }
                else
                {
                    UI.UnitWindow.SpherePanel.Visible = true;
                    // Every player above the independents has a leader, and a leader that fell stays with his player.
                    if (UI.Engine.StrategicMap.Players.GetPlayers(selectedHero.Player).Leader!.SphereCount > 0)
                    {
                        UI.UnitWindow.Sphere1Button.Visible = true;
                        MagicSphere sphere = UI.Engine.StrategicMap.Players.GetPlayers(selectedHero.Player).Leader!.GetSpheres(0);
                        int sphereToImage = UI.General.SphereToImage(sphere);
                        UI.UnitWindow.Sphere1Button.ImageLibraryIndexUp = sphereToImage;
                    }
                    else
                    {
                        UI.UnitWindow.Sphere1Button.Visible = false;
                    }

                    if (UI.Engine.StrategicMap.Players.GetPlayers(selectedHero.Player).Leader!.SphereCount > 1)
                    {
                        UI.UnitWindow.Sphere2Button.Visible = true;
                        MagicSphere sphere = UI.Engine.StrategicMap.Players.GetPlayers(selectedHero.Player).Leader!.GetSpheres(1);
                        int sphereToImage = UI.General.SphereToImage(sphere);
                        UI.UnitWindow.Sphere2Button.ImageLibraryIndexUp = sphereToImage;
                    }
                    else
                    {
                        UI.UnitWindow.Sphere2Button.Visible = false;
                    }

                    if (UI.Engine.StrategicMap.Players.GetPlayers(selectedHero.Player).Leader!.SphereCount > 2)
                    {
                        UI.UnitWindow.Sphere3Button.Visible = true;
                        MagicSphere sphere = UI.Engine.StrategicMap.Players.GetPlayers(selectedHero.Player).Leader!.GetSpheres(2);
                        int sphereToImage = UI.General.SphereToImage(sphere);
                        UI.UnitWindow.Sphere3Button.ImageLibraryIndexUp = sphereToImage;
                    }
                    else
                    {
                        UI.UnitWindow.Sphere3Button.Visible = false;
                    }

                    if (UI.Engine.StrategicMap.Players.GetPlayers(selectedHero.Player).Leader!.SphereCount > 3)
                    {
                        UI.UnitWindow.Sphere4Button.Visible = true;
                        MagicSphere sphere = UI.Engine.StrategicMap.Players.GetPlayers(selectedHero.Player).Leader!.GetSpheres(3);
                        int sphereToImage = UI.General.SphereToImage(sphere);
                        UI.UnitWindow.Sphere4Button.ImageLibraryIndexUp = sphereToImage;
                    }
                    else
                    {
                        UI.UnitWindow.Sphere4Button.Visible = false;
                    }

                    if (UI.Engine.StrategicMap.Players.GetPlayers(selectedHero.Player).Leader!.SphereCount > 4)
                    {
                        UI.UnitWindow.Sphere5Button.Visible = true;
                        MagicSphere sphere = UI.Engine.StrategicMap.Players.GetPlayers(selectedHero.Player).Leader!.GetSpheres(4);
                        int sphereToImage = UI.General.SphereToImage(sphere);
                        UI.UnitWindow.Sphere5Button.ImageLibraryIndexUp = sphereToImage;
                    }
                    else
                    {
                        UI.UnitWindow.Sphere5Button.Visible = false;
                    }

                    if (UI.Engine.StrategicMap.Players.GetPlayers(selectedHero.Player).Leader!.SphereCount > 5)
                    {
                        UI.UnitWindow.Sphere6Button.Visible = true;
                        MagicSphere sphere = UI.Engine.StrategicMap.Players.GetPlayers(selectedHero.Player).Leader!.GetSpheres(5);
                        int sphereToImage = UI.General.SphereToImage(sphere);
                        UI.UnitWindow.Sphere6Button.ImageLibraryIndexUp = sphereToImage;
                    }
                    else
                    {
                        UI.UnitWindow.Sphere6Button.Visible = false;
                    }

                    if (UI.Engine.StrategicMap.Players.GetPlayers(selectedHero.Player).Leader!.SphereCount > 6)
                    {
                        UI.UnitWindow.Sphere7Button.Visible = true;
                        MagicSphere sphere = UI.Engine.StrategicMap.Players.GetPlayers(selectedHero.Player).Leader!.GetSpheres(6);
                        int sphereToImage = UI.General.SphereToImage(sphere);
                        UI.UnitWindow.Sphere7Button.ImageLibraryIndexUp = sphereToImage;
                    }
                    else
                    {
                        UI.UnitWindow.Sphere7Button.Visible = false;
                    }

                    string leaderSpheres = UI.Engine.TranslateResourceString(s_leaderSpheresText);
                    UI.UnitWindow.SphereLabel.Text = leaderSpheres;
                }

                StrategicMap getPlayersStrategicMap = UI.Engine.StrategicMap;
                if ((getPlayersStrategicMap.Combat is null && selectedHero.Player == getPlayersStrategicMap.SeatedPlayer) || (getPlayersStrategicMap.Combat is not null && getPlayersStrategicMap.Combat.CombatData.Players.GetPlayers((sbyte)getPlayersStrategicMap.Combat.CombatData.CurrentPlayer).Player == PlayerIdExtensions.ToOriginal(selectedHero.Player)))
                {
                    string items = UI.Engine.TranslateResourceString(s_itemsText);
                    _ = UI.UnitWindow.UnitTabs.Items.Add(items);
                }

                if (selectedHero.GetCastingPointsMax() > 0)
                {
                    UI.UnitWindow.ManaLabel.Visible = true;
                    int castingPoints = selectedHero.GetCastingPoints();
                    int castingPointsMax = selectedHero.GetCastingPointsMax();
                    UI.UnitWindow.ManaLabel.Text = $"{castingPoints.ToString(CultureInfo.InvariantCulture)}/{castingPointsMax.ToString(CultureInfo.InvariantCulture)}";
                    UI.UnitWindow.ManaIcon.Visible = true;
                }

                UI.UnitWindow.ItemUseButton.Visible = false;
                UI.UnitWindow._groundOffset = 0;
                string level = UI.Engine.TranslateResourceString(s_levelText);
                int hLevel = selectedHero.GetLevel();
                UI.UnitWindow.LevelLabel.Text = $"{level} {hLevel.ToString(CultureInfo.InvariantCulture)}";
                UI.UnitWindow.InfoLeaderPanel.Visible = true;
                UI.UnitWindow.InfoTextPanel.Visible = false;
                string nickname = selectedHero.GetNickname();
                UI.UnitWindow.UnitNameLabel.Text = $"{selectedHero.HeroName} {nickname}";
            }

            string exp = UI.Engine.TranslateResourceString(s_experienceText);
            int experience = selectedUnit.GetExperience();
            int nextLevelExperience = selectedUnit.GetNextLevelExperience();
            UI.UnitWindow.ExperienceLabel.Text = $"{exp} ({experience.ToString(CultureInfo.InvariantCulture)}/{nextLevelExperience.ToString(CultureInfo.InvariantCulture)})";
            UI.UnitWindow.MainWindow.Cursor = 0;
            if (UI.UnitWindow.UnitTabs.Items.Count <= UI.UnitWindow.UnitTabs.Selected || UI.UnitWindow.UnitTabs.Selected < 0)
            {
                UI.UnitWindow.UnitTabs.Selected = 0;
            }

            UI.UnitWindow.MainWindow.Visible = true;
            if (selectedHero is not null && ((UI.Engine.StrategicMap.Combat is null && selectedHero.Player == UI.Engine.StrategicMap.SeatedPlayer) || (UI.Engine.StrategicMap.Combat is not null && UI.Engine.StrategicMap.Combat.CombatData.Players.GetPlayers((sbyte)UI.Engine.StrategicMap.Combat.CombatData.CurrentPlayer).Player == PlayerIdExtensions.ToOriginal(selectedHero.Player))))
            {
                // Each slot is read again after its test.
                if (selectedHero.Inventory.Items.GetItem(0) is not null)
                {
                    Item inventory = selectedHero.Inventory.Items.GetItem(0)!;
                    UI.UnitWindow.Backpack1CheckBox.Tag = inventory.ItemId;
                }
                else
                {
                    UI.UnitWindow.Backpack1CheckBox.Tag = -1;
                }

                if (selectedHero.Inventory.Items.GetItem(1) is not null)
                {
                    Item inventory = selectedHero.Inventory.Items.GetItem(1)!;
                    UI.UnitWindow.Backpack2CheckBox.Tag = inventory.ItemId;
                }
                else
                {
                    UI.UnitWindow.Backpack2CheckBox.Tag = -1;
                }

                if (selectedHero.Inventory.Items.GetItem(2) is not null)
                {
                    Item inventory = selectedHero.Inventory.Items.GetItem(2)!;
                    UI.UnitWindow.Backpack3CheckBox.Tag = inventory.ItemId;
                }
                else
                {
                    UI.UnitWindow.Backpack3CheckBox.Tag = -1;
                }

                if (selectedHero.Inventory.Items.GetItem(3) is not null)
                {
                    Item inventory = selectedHero.Inventory.Items.GetItem(3)!;
                    UI.UnitWindow.Backpack4CheckBox.Tag = inventory.ItemId;
                }
                else
                {
                    UI.UnitWindow.Backpack4CheckBox.Tag = -1;
                }

                if (selectedHero.Inventory.Items.GetItem(4) is not null)
                {
                    Item inventory = selectedHero.Inventory.Items.GetItem(4)!;
                    UI.UnitWindow.Backpack5CheckBox.Tag = inventory.ItemId;
                }
                else
                {
                    UI.UnitWindow.Backpack5CheckBox.Tag = -1;
                }

                if (selectedHero.Inventory.Items.GetItem(5) is not null)
                {
                    Item inventory = selectedHero.Inventory.Items.GetItem(5)!;
                    UI.UnitWindow.Backpack6CheckBox.Tag = inventory.ItemId;
                }
                else
                {
                    UI.UnitWindow.Backpack6CheckBox.Tag = -1;
                }

                if (selectedHero.Inventory.Items.GetItem(6) is not null)
                {
                    Item inventory = selectedHero.Inventory.Items.GetItem(6)!;
                    UI.UnitWindow.Backpack7CheckBox.Tag = inventory.ItemId;
                }
                else
                {
                    UI.UnitWindow.Backpack7CheckBox.Tag = -1;
                }

                if (selectedHero.Inventory.Items.GetItem(7) is not null)
                {
                    Item inventory = selectedHero.Inventory.Items.GetItem(7)!;
                    UI.UnitWindow.Backpack8CheckBox.Tag = inventory.ItemId;
                }
                else
                {
                    UI.UnitWindow.Backpack8CheckBox.Tag = -1;
                }

                if (selectedHero.HeroItems.GetPositionItem(HeroItemPosition.AttackSlot) is not null)
                {
                    Item positionItem = selectedHero.HeroItems.GetPositionItem(HeroItemPosition.AttackSlot)!;
                    UI.UnitWindow.AttackSlotCheckBox.Tag = positionItem.ItemId;
                }
                else
                {
                    UI.UnitWindow.AttackSlotCheckBox.Tag = -1;
                }

                if (selectedHero.HeroItems.GetPositionItem(HeroItemPosition.DefenseSlot) is not null)
                {
                    Item positionItem = selectedHero.HeroItems.GetPositionItem(HeroItemPosition.DefenseSlot)!;
                    UI.UnitWindow.DefendSlotCheckBox.Tag = positionItem.ItemId;
                }
                else
                {
                    UI.UnitWindow.DefendSlotCheckBox.Tag = -1;
                }

                if (selectedHero.HeroItems.GetPositionItem(HeroItemPosition.HeadSlot) is not null)
                {
                    Item positionItem = selectedHero.HeroItems.GetPositionItem(HeroItemPosition.HeadSlot)!;
                    UI.UnitWindow.HeadSlotCheckBox.Tag = positionItem.ItemId;
                }
                else
                {
                    UI.UnitWindow.HeadSlotCheckBox.Tag = -1;
                }

                if (selectedHero.HeroItems.GetPositionItem(HeroItemPosition.TorsoSlot) is not null)
                {
                    Item positionItem = selectedHero.HeroItems.GetPositionItem(HeroItemPosition.TorsoSlot)!;
                    UI.UnitWindow.TorsoSlotCheckBox.Tag = positionItem.ItemId;
                }
                else
                {
                    UI.UnitWindow.TorsoSlotCheckBox.Tag = -1;
                }

                if (selectedHero.HeroItems.GetPositionItem(HeroItemPosition.LeftRingSlot) is not null)
                {
                    Item positionItem = selectedHero.HeroItems.GetPositionItem(HeroItemPosition.LeftRingSlot)!;
                    UI.UnitWindow.LeftRingCheckBox.Tag = positionItem.ItemId;
                }
                else
                {
                    UI.UnitWindow.LeftRingCheckBox.Tag = -1;
                }

                if (selectedHero.HeroItems.GetPositionItem(HeroItemPosition.RightRingSlot) is not null)
                {
                    Item positionItem = selectedHero.HeroItems.GetPositionItem(HeroItemPosition.RightRingSlot)!;
                    UI.UnitWindow.RightRingCheckBox.Tag = positionItem.ItemId;
                }
                else
                {
                    UI.UnitWindow.RightRingCheckBox.Tag = -1;
                }

                UI.UnitWindow.UpdateGround(0);
                _selectedItem = null;
                UI.UnitWindow.Backpack1CheckBox.Checked = false;
                UI.UnitWindow.Backpack2CheckBox.Checked = false;
                UI.UnitWindow.Backpack3CheckBox.Checked = false;
                UI.UnitWindow.Backpack4CheckBox.Checked = false;
                UI.UnitWindow.Backpack5CheckBox.Checked = false;
                UI.UnitWindow.Backpack6CheckBox.Checked = false;
                UI.UnitWindow.Backpack7CheckBox.Checked = false;
                UI.UnitWindow.Backpack8CheckBox.Checked = false;
                UI.UnitWindow.AttackSlotCheckBox.Checked = false;
                UI.UnitWindow.DefendSlotCheckBox.Checked = false;
                UI.UnitWindow.HeadSlotCheckBox.Checked = false;
                UI.UnitWindow.TorsoSlotCheckBox.Checked = false;
                UI.UnitWindow.LeftRingCheckBox.Checked = false;
                UI.UnitWindow.RightRingCheckBox.Checked = false;
                UI.UnitWindow.ItemUseButton.Visible = false;
            }

            if (selectedUnit is not null)
            {
                int hitPoints = selectedUnit.GetHitPoints();
                int hits = selectedUnit.GetHits();
                UI.UnitWindow.UnitHitsLabel.Text = $"{hitPoints.ToString(CultureInfo.InvariantCulture)}/{hits.ToString(CultureInfo.InvariantCulture)}";
                if (UI.Engine.StrategicMap.CombatMap is null)
                {
                    int movePoints = selectedUnit.GetMovePoints();
                    int moves = selectedUnit.Moves;
                    UI.UnitWindow.UnitMovesLabel.Text = $"{movePoints.ToString(CultureInfo.InvariantCulture)}/{moves.ToString(CultureInfo.InvariantCulture)}";
                }
                else
                {
                    if (UI.General.CombatUnit is not null)
                    {
                        int moves = UI.General.CombatUnit.Unit.Moves;
                        UI.UnitWindow.UnitMovesLabel.Text = $"{UI.General.CombatUnit.Unit.MovePoints.ToString(CultureInfo.InvariantCulture)}/{moves.ToString(CultureInfo.InvariantCulture)}";
                    }
                }

                int attack = selectedUnit.GetAttack();
                UI.UnitWindow.UnitAttackLabel.Text = attack.ToString(CultureInfo.InvariantCulture);
                int damage = selectedUnit.GetDamage();
                UI.UnitWindow.UnitDamageLabel.Text = damage.ToString(CultureInfo.InvariantCulture);
                int defense = selectedUnit.GetDefense();
                UI.UnitWindow.UnitDefenseLabel.Text = defense.ToString(CultureInfo.InvariantCulture);
                int resistance = selectedUnit.GetResistance();
                UI.UnitWindow.UnitResistanceLabel.Text = resistance.ToString(CultureInfo.InvariantCulture);
                MoveTypes moveTypes = selectedUnit.GetMoveTypes();
                int moveIconIndex = UI.General.MoveTypesToInt32(moveTypes);
                UI.UnitWindow.UnitMovesIcon.CurrentImage = moveIconIndex;
                if (selectedUnit.GetManaUpkeep() > 0)
                {
                    int manaUpkeep = selectedUnit.GetManaUpkeep();
                    UI.UnitWindow.UpkeepLabel.Text = manaUpkeep.ToString(CultureInfo.InvariantCulture);
                    UpkeepIcon.CurrentImage = 52;
                }
                else
                {
                    int upkeep = selectedUnit.GetUpkeep();
                    UI.UnitWindow.UpkeepLabel.Text = upkeep.ToString(CultureInfo.InvariantCulture);
                    UpkeepIcon.CurrentImage = 51;
                }

                Units.Alignment alignment = selectedUnit.GetAlignment();
                AlignmentImage.Visible = alignment != Units.Alignment.Unaligned;
                switch (selectedUnit.GetAlignment())
                {
                    case Units.Alignment.PureGood:
                        AlignmentImage.CurrentImage = 31;
                        break;
                    case Units.Alignment.Good:
                        AlignmentImage.CurrentImage = 32;
                        break;
                    case Units.Alignment.PureNeutral:
                    case Units.Alignment.Neutral:
                        AlignmentImage.CurrentImage = 33;
                        break;
                    case Units.Alignment.Evil:
                        AlignmentImage.CurrentImage = 34;
                        break;
                    case Units.Alignment.PureEvil:
                        AlignmentImage.CurrentImage = 35;
                        break;
                    case Units.Alignment.Unaligned:
                    default:
                        break;
                }

                Units.Alignment uAlignment = selectedUnit.GetAlignment();
                string alignmentText = UI.Engine.TranslateResourceString(GameText.AlignmentTexts[(int)uAlignment]);
                AlignmentLabel.Text = alignmentText;
                UI.UnitWindow.AbilityAbilityList.Items.Clear();
                UI.UnitWindow.AbilityTypeList.Items.Clear();
                UI.UnitWindow.AbilitySourceList.Items.Clear();
                Troop.Morale morale = selectedUnit.GetMorale();
                string moraleText = UI.Engine.TranslateResourceString(s_moraleTexts[(int)morale]);
                string format = AbilityRules.Format(UI.Engine.TranslateResourceString(s_moraleFormat), arguments: [moraleText]);
                MoraleLabel.Text = format;
                UnitType unitType = selectedUnit.GetUnitType();
                MoraleLabel.Visible = unitType != UnitType.Machine;
                if (UI.Engine.StrategicMap.CombatMap is null)
                {
                    selectedUnit.ListAbilityInfo(AbilityAbilityList.Items, types: AbilityTypeList.Items, sources: AbilitySourceList.Items);
                    AbilityAbilityList.Items.SortStrings(compare: CompareUnitAbilities, linkedStrings: [AbilityTypeList.Items, AbilitySourceList.Items]);
                }
                else
                {
                    if (UI.General.CombatUnit is not null && UI.General.CombatUnit.UnitOrNull is not null && UI.General.CombatUnit.Unit.TroopOrNull is not null)
                    {
                        UI.General.CombatUnit.Unit.Troop.ListAbilityInfo(AbilityAbilityList.Items, types: AbilityTypeList.Items, sources: AbilitySourceList.Items);
                        AbilityAbilityList.Items.SortStrings(compare: CompareUnitAbilities, linkedStrings: [AbilityTypeList.Items, AbilitySourceList.Items]);
                    }
                }

                UI.UnitWindow.AbilityAbilityList.Selected = -1;
                UI.UnitWindow.T1AbilityLBChange(AbilityAbilityList);
                MainWindow.IsDrawn = false;
            }
        }
    }
}
