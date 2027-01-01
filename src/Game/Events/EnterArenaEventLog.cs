// Translated from Arena.pas.
using System.Globalization;
using Aow.Engine.Nodes;
using Aow.Game.Magic.Abilities;
using Aow.Game.Units;
using Aow.Game.World.Structures;
using static Aow.Rtl.DelphiFormat;

namespace Aow.Game.Events;

// Arena, SelectedUnits, TrainableUnits, UnitIds
public partial class EnterArenaEventLog(CustomNode? owner, EngineObject holder) : EventLog(owner, holder: holder)
{

    // The arena sets it when it creates the log.
    public Arena Arena { get; init; } = null!;

    public TroopSelection SelectedUnits
    {
        get;
        set => field = TroopSelection.Of(TrainableUnits, selected: value);
    }

    public TroopSelection TrainableUnits { get; set; }
    public List<int> UnitIds { get; } = [];

    // Arena.pas:271
    public int Count => UnitIds.Count;

    // Arena.pas:274
    public Troop? this[int index]
    {
        get
        {
            if (index >= 0 && index < UnitIds.Count)
            {
                int unitId = UnitIds[index];
                return Engine.StrategicMap.UnitControl.FindUnitInPlay(unitId);
            }
            else
            {
                return null;
            }
        }
    }

    /// <summary>Whether a unit of the log is still in the game. The window closes without one.</summary>
    public bool HasUnitInPlay() => UnitIds.Exists(unitId => Engine.StrategicMap.UnitControl.FindUnitInPlay(unitId) is not null);

    // Arena.pas:284
    public Verdict Train()
    {
        List<int> unitIds = [.. SelectedUnits.Select(troop => troop.UnitId)];
        return Arena.TrainUnits(Engine.StrategicMap.SeatedPlayer, units: unitIds);
    }

    // Arena.pas:294
    public Verdict CanTrain()
    {
        List<int> unitIds = [.. SelectedUnits.Select(troop => troop.UnitId)];
        return Arena.CanTrainUnits(Engine.StrategicMap.SeatedPlayer, unitIds: unitIds);
    }

    // Arena.pas:304
    public string GetSelectionInfo()
    {
        int totalCost = 0;
        foreach (Troop troop in SelectedUnits)
        {
            if (troop.IsInPlay && Arena.UnitTrainCost(troop) is { } cost)
            {
                totalCost += cost;
            }
        }

        return totalCost != 0 ? Format(AbilityRules.TranslateResourceString(Engine, text: s_totalCostFormat), args: [totalCost.ToString(CultureInfo.InvariantCulture)]) : "";
    }

    private static readonly string s_totalCostFormat = "Total Cost: %s";

}
