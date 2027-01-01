namespace Aow.Game.World.Map;

/// <summary>What harms the units that stand on a field or walk over it, as the picture of the field shows it.</summary>
[Flags]
public enum FieldHazards : byte
{
    None = 0,
    Poison = 1 << 0,
    Fire = 1 << 1,
    HolyGround = 1 << 2,
    UnholyGround = 1 << 3,
    PoisonPlant = 1 << 4,
}
