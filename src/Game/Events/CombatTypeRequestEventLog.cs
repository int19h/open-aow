// Translated from AoWE.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;

using Aow.Game.Commands;

using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;

namespace Aow.Game.Events;

// selection. location. TokenEvent. owned object
public partial class CombatTypeRequestEventLog(CustomNode? owner, EngineObject holder) : EventLog(owner, holder: holder)
{
    public CombatType CombatType { get; private set; }
    public PlayerId? AttackerPlayer { get; set; } = PlayerId.Independent;
    public PlayerId? DefenderPlayer { get; set; } = PlayerId.Independent;
    public MapCoordinate Location { get; set; }

    /// <summary>The move that waits for the answer. Only the request that starts a new move names it.</summary>
    public TokenEvent? TokenEvent { get; init; }

    public bool CreateNewMove { get; init; }
    // Only the request that starts a new move names its army.
    public ArmyId? ArmyId { get; init; }

    // Combat2.pas:27
    public void Select(CombatType combatType) => CombatType = combatType;

    // Combat2.pas:30
    public void SetCenterLocation(int x, int y, int mapLevel)
    {
        {
            Location = Location with { X = (sbyte)x };
            Location = Location with { Y = (sbyte)y };
        }
        Location = Location with { MapLevel = (sbyte)mapLevel };
    }
}
