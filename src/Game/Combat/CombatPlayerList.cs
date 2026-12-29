// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Game.Session;
using Aow.Rtl;

namespace Aow.Game.Combat;

public sealed class CombatPlayerList(CustomNode? owner) : OwningNode(owner), IChildList<CombatPlayer>
{
    // The child in slot index, read as the original reads the list, without a range check.
    // AcceptsChild admits only a CombatPlayer, so the cast never fails.
    public new CombatPlayer this[int index] => GetChild<CombatPlayer>(index);

    protected sealed override bool AcceptsChild(EngineObject child) => child is CombatPlayer;

    int IChildSink<CombatPlayer>.AddChild(CombatPlayer child) => AddChild(child);

    public IEnumerable<CombatPlayerId> Ids
    {
        get
        {
            for (int index = 0; index < Count; index++)
            {
                yield return CombatPlayerId.FromInt32(index);
            }
        }
    }

    // Combat2.pas:132
    public CombatPlayer GetPlayers(CombatPlayerId id) => this[id.Index];

    // The combat setup of the caller holds only the named player kind, so the cast never fails there.
    public T GetPlayers<T>(CombatPlayerId id) where T : CombatPlayer => (T)this[id.Index];

    // Combat2.pas:135
    public CombatPlayerId? IndexOfPlayer(PlayerId? player) => CombatPlayerId.FromOriginal(this.FindLastIndex(combatPlayer => combatPlayer.Player == player));

    // Combat2.pas:146
    public CombatPlayerId? IndexOf(PlayerId? player, int relation) => CombatPlayerId.FromOriginal(this.FindLastIndex(combatPlayer => combatPlayer.Player == player && combatPlayer.IndependentRelation == relation));
}
