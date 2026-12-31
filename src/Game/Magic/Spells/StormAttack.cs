using Aow.Game.Combat;

namespace Aow.Game.Magic.Spells;

/// <summary>
/// The attack that a storm makes on each unit. Troop.IncomingStorm rolls it, and Army.EvalStormDamage judges it for
/// the computer player.
/// </summary>
internal readonly record struct StormAttack(int Attack, int Damage, DamageType DamageType)
{
    /// <summary>The attack of the storm. A number that is no storm makes no attack.</summary>
    public static StormAttack Of(StormType storm) => storm switch
    {
        StormType.Fire => new(Attack: 7, Damage: 5, DamageType: DamageType.Fire),
        StormType.Death => new(Attack: 7, Damage: 4, DamageType: DamageType.Death),
        StormType.Holy => new(Attack: 7, Damage: 5, DamageType: DamageType.Holy),
        StormType.Ice => new(Attack: 7, Damage: 5, DamageType: DamageType.Cold),
        StormType.Lightning => new(Attack: 8, Damage: 7, DamageType: DamageType.Lightning),
        StormType.Pestilence => new(Attack: 4, Damage: 3, DamageType: DamageType.Poison),
        StormType.None or _ => new(Attack: 0, Damage: 0, DamageType: DamageType.NonSpecific),
    };
}
