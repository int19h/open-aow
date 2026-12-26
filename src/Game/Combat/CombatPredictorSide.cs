// Translated from AoWE.pas.

namespace Aow.Game.Combat;

// dirty flag. FStrength (ten Integers indexed by TDamageType)
public sealed class CombatPredictorSide : CombatPredictorUnitList
{
    public byte[] UnitsChangedFlags { get; } = new byte[4];
    public int[] Strength { get; } = new int[10];

    // CombatPredictor.pas:278
    public void Reset() => Array.Clear(Strength);
}
