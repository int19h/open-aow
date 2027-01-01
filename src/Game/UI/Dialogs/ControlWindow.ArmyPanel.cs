using System.Globalization;
using Aow.Game.AI.Groups;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.Units;

namespace Aow.Game.UI.Dialogs;

public sealed partial class ControlWindow
{
    // The clear frame and the checked frame of a unit slot. AOWControlWin.pas:375.
    private const int UnitFrameClear = 12;
    private const int UnitFrameChecked = 26;

    // Original AoW.exe loads the three-space string. The recovered UpdateArmy source has one space
    // at all eight labels
    public static string UnitMoveText(int points) => $"   {points.ToString(CultureInfo.InvariantCulture)}";

    public void UpdateArmy()
    {
        CheckBox[] checkBoxes = [Unit1CheckBox, Unit2CheckBox, Unit3CheckBox, Unit4CheckBox, Unit5CheckBox, Unit6CheckBox, Unit7CheckBox, Unit8CheckBox];
        Frame[] emptyFrames = [EmptySlot1Frame, EmptySlot2Frame, EmptySlot3Frame, EmptySlot4Frame, EmptySlot5Frame, EmptySlot6Frame, EmptySlot7Frame, EmptySlot8Frame];
        Frame[] emptyCheckFrames = [EmptyCheck1Frame, EmptyCheck2Frame, EmptyCheck3Frame, EmptyCheck4Frame, EmptyCheck5Frame, EmptyCheck6Frame, EmptyCheck7Frame, EmptyCheck8Frame];
        Frame[] frames = [Unit1Frame, Unit2Frame, Unit3Frame, Unit4Frame, Unit5Frame, Unit6Frame, Unit7Frame, Unit8Frame];
        Image[] moveIcons = [Unit1MovesIcon, Unit2MovesIcon, Unit3MovesIcon, Unit4MovesIcon, Unit5MovesIcon, Unit6MovesIcon, Unit7MovesIcon, Unit8MovesIcon];
        Gauge[] gauges = [Unit1Gauge, Unit2Gauge, Unit3Gauge, Unit4Gauge, Unit5Gauge, Unit6Gauge, Unit7Gauge, Unit8Gauge];
        for (int i = 0; i < checkBoxes.Length; i++)
        {
            checkBoxes[i].Checked = false;
            emptyFrames[i].Visible = emptyCheckFrames[i].Visible = true;
            frames[i].ImageLibraryIndexFrame = UnitFrameClear;
        }
        PartyActionLabel1.Visible = PartyActionLabel2.Visible = false;
        // TheMapArmySelected sets the army before this call.
        Army army = UI.General.UnitList!;
        bool isReadOnly = army.Player != UI.Engine.StrategicMap.SeatedPlayer;
        if (army.Player == PlayerId.Independent)
        {
            PartyMovesPanel.Visible = false;
            PartyInfoPanel.Visible = true;
            PartyInfoLabel.Text = "";
            isReadOnly = true;
            PartyActionLabel1.Visible = PartyActionLabel2.Visible = true;
            PartyActionLabel1.Text = UI.Engine.TranslateResourceString(s_partyActionText);
            PartyActionLabel2.Text = UI.Engine.TranslateResourceString(((int)army.GetBehavior(TroopSelection.All(army)) & 0b0111_1111) switch
            {
                (int)GroupBehavior.Patrol => s_patrollingText,
                (int)GroupBehavior.Guard or (int)GroupBehavior.GuardArea => s_guardingText,
                (int)GroupBehavior.Scout => s_scoutingText,
                (int)GroupBehavior.Refuge => s_seekingRefugeText,
                (int)GroupBehavior.Raid => s_raidingText,
                // Aggressive is the stored value. The label is the hunting line. Hunt is a different behavior.
                (int)GroupBehavior.Aggressive => s_huntingText,
                (int)GroupBehavior.Defensive => s_protectingText,
                (int)GroupBehavior.Fortify => s_fortifiedText,
                // Suicidal is the stored value. The label is the berserk line.
                (int)GroupBehavior.Suicidal => s_berserkText,
                _ => s_wanderingText
            });
        }
        else if (isReadOnly)
        {
            PartyMovesPanel.Visible = false;
            PartyInfoPanel.Visible = true;
            PartyInfoLabel.Text = AbilityRules.Format(UI.Engine.TranslateResourceString(s_partyOwnerFormat), arguments: [UI.Engine.TranslateResourceString(GameTables.RaceNamesPluralTexts[UI.Engine.StrategicMap.Players[army.Player].RequiredRace])]);
            PartyControlPanel.Visible = false;
        }
        else
        {
            PartyMovesPanel.Visible = true;
            PartyInfoPanel.Visible = false;
            MoveIcon.Visible = true;
            MoveIcon.CurrentImage = UI.General.MoveTypesToInt32(army.GetPartyMoves(TroopSelection.All(army)));
            MovesLabel.Text = army.MovePoints(TroopSelection.All(army)).ToString(CultureInfo.InvariantCulture);
            UI.ControlWindow.ShowSelection();
            PartyControlPanel.Visible = true;
            PartyGuardCheckBox.Checked = army.UserMode.Contains(ArmyUserModes.Guard);
        }
        for (int i = 0; i < UI.General.SelectedUnits.Length; i++)
        {
            int unitIndex = UI.General.SelectedUnits[i];
            if (unitIndex == -1)
            {
                continue;
            }

            Troop troop = army.Units[unitIndex];
            TroopSelection selection = TroopSelection.Of(army.Units, selected: [troop]);
            moveIcons[i].CurrentImage = UI.General.MoveTypesToInt32(army.MoveTypes(selection));
            gauges[i].Max = troop.Hits;
            gauges[i].Position = troop.GetHitPoints();
            checkBoxes[i].Text = UnitMoveText(army.MovePoints(selection));
            emptyFrames[i].Visible = false;
            checkBoxes[i].Visible = !isReadOnly;
            emptyCheckFrames[i].Visible = isReadOnly;
        }
        if (!UI.TaskBar.HasParty)
        {
            MainWindow.Visible = true;
        }

        UI.TaskBar.HasParty = true;
    }
}
