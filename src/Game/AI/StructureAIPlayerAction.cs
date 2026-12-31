// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Game.Session;
using Aow.Game.World.Map;

using Aow.Game.World.Structures;

namespace Aow.Game.AI;

// { Interface declaration run owned by P1. }
public class StructureAIPlayerAction(CustomNode? owner) : AIPlayerAction(owner)
{

    public AIPlayerProcessPhase Phase { get; protected init; }

    // The structures that are left, worked through from the last to the first.
    private readonly List<Structure> _structures = [];

    // Structur.PAS:3330
    public override bool Activate()
    {
        _ = base.Activate();
        if (PlayerIdExtensions.ToOriginal(Control.Player.PlayerIndex) > 0)
        {
            StrategicMap strategicMap = Engine.StrategicMap;
            for (int i = 0, last = strategicMap.StructureControl.Count - 1; i <= last; i++)
            {
                // The index is below the count.
                _structures.Add(strategicMap.StructureControl[i]!);
            }

            return true;
        }
        else
        {
            return false;
        }
    }

    // Structur.PAS:3344
    public override bool Process()
    {
        bool waiting = false;
        while (!waiting && _structures.Count != 0 && Engine.StrategicMap.AIExecutor.ProcessTimeLeft > 0 && !Control.Player.IsBusy)
        {
            // The work on an earlier entry can end a later one.
            Structure structure = _structures[^1];
            if (Engine.StrategicMap.StructureControl.Contains(structure))
            {
                waiting = structure.ExecuteAI(Control.Player.PlayerIndex, phase: (int)Phase);
            }

            if (!waiting)
            {
                _structures.RemoveAt(_structures.Count - 1);
            }
        }

        return _structures.Count != 0;
    }
}
