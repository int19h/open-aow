
using Aow.Game.AI;
using Aow.Game.AI.Groups;
using Aow.Game.Session;
using Aow.Game.World.Structures;

namespace Aow.Game.World.Map;

public partial class MapField
{
    // The target on this field, and null for a field without one.
    public AITargetData? GetAITarget(AIGroupControl control, in AITargetInfo info)
    {
        AITargetQuery query = new() { Info = info };
        _ = Ask<IAITarget, bool>((target, visit) => target.UpdateAITarget(query, visit: visit));
        return query.Data.Priority != 0 ? query.Data : null;
    }

    public DefenseRequirements GetDefenseRequirements(PlayerId? player)
    {
        PlayerId? normalizedPlayer = player.NormalizeOptional();
        return Ask<Structure, DefenseRequirements>((structure, visit) => structure.GetDefenseRequirements(normalizedPlayer, visit: visit)) ?? default;
    }
}
