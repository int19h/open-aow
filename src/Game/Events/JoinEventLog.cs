// Translated from AoWE.pas.
using Aow.Engine;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.Events;

// { Interface declaration run owned by P5. }
// FirstUnitID, UnitIDs, Location, Selection, JoinIndex, JoinMessage, Gold, JoinMode, Text
public class JoinEventLog(CustomNode? owner, EngineObject holder) : EventLog(owner, holder: holder)
{

    public int FirstUnitId { get; set; }

    public List<int> UnitIds { get; } = [];

    /// <summary>The stored default of <see cref="UnitIds"/>, 0 from the constructor. A load keeps a different one.</summary>
    public int UnitIdsDefault { get; private set; }

    private MapCoordinate _location = MapCoordinate.None;

    /// <summary>The ids of the selected offered units. The live troops are resolved only when used.</summary>
    public List<int> SelectedUnits { get; } = [];

    public bool SelectionIsAll { get; private set; }

    private int? _pendingSelection;

    public int Selection
    {
        get
        {
            if (_pendingSelection is not int pending)
            {
                return ArmySelectionMask.WriteIds(SelectedUnits, UnitIds, isAll: SelectionIsAll);
            }

            if (UnitIds.Count == 0)
            {
                return pending;
            }

            ApplySelection(pending);
            return ArmySelectionMask.WriteIds(SelectedUnits, UnitIds, isAll: SelectionIsAll);
        }
        set
        {
            if (UnitIds.Count == 0)
            {
                _pendingSelection = value;
                SelectionIsAll = value == 255;
                SelectedUnits.Clear();
            }
            else
            {
                ApplySelection(value);
            }
        }
    }

    private void ApplySelection(int selection)
    {
        (List<int> unitIds, bool isAll) = ArmySelectionMask.ReadIds(UnitIds, selection: selection);
        SelectedUnits.Clear();
        SelectedUnits.AddRange(unitIds);
        SelectionIsAll = isAll;
        _pendingSelection = null;
    }

    // The entry of the logbook that offered the join, and null when none did.
    public EventLogId? JoinIndex { get; set; }

    public DelphiStringList JoinMessage { get; } = [];

    public int Gold { get; set; }
    public JoinMode JoinMode { get; set; }
    public string Text { get; set; } = "";

    // Diplomacy.pas:19
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        FirstUnitId = persister.Int32("FirstUnitId", value: FirstUnitId);
        UnitIdsDefault = persister.Int32List(name: "UnitIds", list: UnitIds, defaultValue: UnitIdsDefault);
        _ = Selection;
        SelectionIsAll = persister.SelectedUnits(UnitIds, selected: SelectedUnits, all: SelectionIsAll);
        persister.Lines(name: "JoinMessage", lines: JoinMessage);
        Gold = persister.Int32("Gold", value: Gold);
        int location = persister.Int32("Location", value: StoredCoordinateImage.From(_location).ToInt32());
        _location = StoredCoordinateImage.FromInt32(location).ReadCheckedLocation("Location", ownDocument: persister.OwnDocument(), refuseOriginal: false);
        JoinMode = persister.Enum("JoinMode", value: JoinMode);
        Text = persister.String("Text", value: Text);
        JoinIndex = persister.OptionalId("JoinIndex", value: JoinIndex, width: IdWidth.Int32);
    }

    // Diplomacy.pas:58
    public virtual bool Validate()
    {
        bool result = true;
        int index = UnitIds.Count;
        while (result && index != 0)
        {
            index -= 1;
            int unitId = UnitIds[index];
            Troop? troop = Engine.StrategicMap.UnitControl.FindUnit(unitId);
            // { Original behavior: missing and dead units do not invalidate the offer. }
            if (troop is not null && troop.Player == PlayerId.Independent)
            {
                MapCoordinate unitLocation = troop.Location;
                int locationX = unitLocation.X;
                int locationY = unitLocation.Y;
                int locationMapLevel = unitLocation.MapLevel;
                MapCoordinate location = new((sbyte)locationX, (sbyte)locationY, (sbyte)locationMapLevel);
                result = _location.X == location.X && _location.Y == location.Y && _location.MapLevel == location.MapLevel;
            }
        }

        return result;
    }

    /// <summary>Whether a unit of the offer is still in the game. An offer that lists no unit has none to lose.</summary>
    public bool HasUnitInPlay() => UnitIds.Count == 0 || UnitIds.Exists(unitId => Engine.StrategicMap.UnitControl.FindUnitInPlay(unitId) is not null);

    public override bool IsDueAfterBattle(PlayerId? seat, bool hasFallen) => base.IsDueAfterBattle(seat, hasFallen) && Validate() && HasUnitInPlay();

    // Diplomacy.pas:80
    /// <summary>
    /// Adds the listed units that are still in play to <paramref name="units"/> and returns the
    /// selected units. A unit that left play after the log was set up is skipped. The original
    /// passes the nil from FindUnit to AddUnit, which faults (Diplomacy.pas:80, deviations.md).
    /// </summary>
    public virtual int ListJoinUnits(UnitUserList units) => ArmySelectionMask.Write(SelectJoinUnits(units), units: units.Units);

    public virtual TroopSelection SelectJoinUnits(UnitUserList units)
    {
        _ = Selection;
        UnitControl unitControl = Engine.StrategicMap.UnitControl;
        List<Troop> selected = [];
        int listedCount = 0;
        for (int i = 0; i < UnitIds.Count; i++)
        {
            int unitId = UnitIds[i];
            if (unitControl.FindUnitInPlay(unitId) is not { } troop)
            {
                continue;
            }

            _ = units.AddUnit(troop);
            listedCount++;
            if (SelectedUnits.Contains(unitId))
            {
                selected.Add(troop);
            }
        }

        return SelectionIsAll && listedCount == UnitIds.Count
            ? TroopSelection.All(units.Units)
            : TroopSelection.Of(units.Units, selected: selected);
    }

    // Diplomacy.pas:93
    public virtual Verdict Accept()
        => Engine.StrategicMap.Players[Player].Gems >= Gold
            ? Verdict.Allow
            : new Verdict.Refused(AbilityRules.TranslateResourceString(Engine, text: GameText.NotEnoughGoldText));

    // Diplomacy.pas:105
    public virtual bool Cancel() => true;

    // Diplomacy.pas:110
    public virtual Verdict Reject() => Verdict.Allow;

    // Diplomacy.pas:33
    public void SetupJoinArmy(Army army, PlayerId? player, JoinMode joinMode)
    {
        FirstUnitId = 0;
        Player = PlayerId.FromOriginal((sbyte)(byte)PlayerIdExtensions.ToOriginal(player));
        int selection = army.GetJoinSelection(player);
        (List<int> selectedUnitIds, bool isAll) = ArmySelectionMask.ReadIds(army.Units.Select(troop => troop.UnitId).ToArray(), selection: selection);
        SelectedUnits.Clear();
        SelectedUnits.AddRange(selectedUnitIds);
        SelectionIsAll = isAll;
        Gold = army.JoinAmount(player, selection);
        JoinMode = joinMode;
        UnitIds.Clear();
        if (SelectedUnits.Count != 0)
        {
            FirstUnitId = SelectedUnits[0];
            int firstIndex = army.Units.IndexOfId(FirstUnitId);
            army.Units[firstIndex].GetJoinMessage(player, count: SelectedUnits.Count - 1, amount: Gold, mode: joinMode, messages: JoinMessage);
        }

        foreach (Troop troop in army.Units)
        {
            UnitIds.Add(troop.UnitId);
        }

        _location = new MapCoordinate(army.Location.X, army.Location.Y, army.Location.MapLevel);
    }
}
