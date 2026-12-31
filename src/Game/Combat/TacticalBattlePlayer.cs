// Translated from AoWTC.pas.
using Aow.Engine.Nodes;
using Aow.Rtl.Host;

namespace Aow.Game.Combat;

// Auto. EndTurn. Index. LastX. LastY. LastUnit
public sealed class TacticalBattlePlayer(CustomNode? owner) : CombatPlayer(owner)
{
    public bool Auto { get; private set; }

    public int LastX { get; set; }
    public int LastY { get; set; }
    public TacticalBattleUnit? LastUnit { get; set; }

    // AoWTC.pas:6419. The original compares the seat with an index that nothing writes, so it means the first
    // player of the battle for every player (deviations.md section 337).
    public void SetAuto(bool auto)
    {
        Auto = auto;
        CombatMap combatMap = Engine.CombatMap;
        CombatPlayerId? index = GateSwitches.EmulateOriginalBugs
            ? CombatPlayerId.FromInt32(0)
            : Owner is CombatPlayerList players ? CombatPlayerId.FromOriginal(players.IndexOfChild(this)) : null;
        if (index is not null && combatMap.SeatedCombatPlayer == index && combatMap.SeatedCombatPlayer == combatMap.CurrentCombatPlayer)
        {
            combatMap.AI.Reset();
        }
    }
}
