// Translated from AoWE.pas.
using Aow.Game.Session;

namespace Aow.Game.Combat;

// { ot=1 }
// { Storm damage summary (20 bytes): $0C friendly damage, $10 enemy damage. }
// Each set keeps the width of its Delphi set: a value is cut to that width when it is assigned.
public readonly struct StormDamageInfo
{
    public PlayerId Player { get; internal init; }
    public sbyte IndependentRelation { get; }

    public readonly DiplomaticRelations FriendlyRelations { get; init; }

    public readonly DiplomaticRelations EnemyRelations { get; init; }

    public int FriendlyValue { get; internal init; }
    public int EnemyValue { get; internal init; }
    public int FriendlyDamage { get; internal init; }
    public int EnemyDamage { get; internal init; }
}
