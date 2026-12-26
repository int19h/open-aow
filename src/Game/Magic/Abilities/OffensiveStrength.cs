using Aow.Game.Combat;

namespace Aow.Game.Magic.Abilities;

/// <summary>How strong an ability is in an attack, and with which types of damage.</summary>
public readonly record struct OffensiveStrength(int Strength, DamageTypes DamageTypes);
