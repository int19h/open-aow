namespace Aow.Game.Combat;

/// <summary>The place in the battle of the player that an event of the battle map names.</summary>
public sealed class CombatPlayerEventArgs(CombatPlayerId combatPlayer) : EventArgs
{
    public CombatPlayerId CombatPlayer { get; } = combatPlayer;
}
