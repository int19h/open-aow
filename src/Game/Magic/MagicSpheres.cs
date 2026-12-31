// Translated from AoWE.pas.
namespace Aow.Game.Magic;

/// <summary>A set of <see cref="MagicSphere"/> values: bit n is the member of ordinal n, as in the stored Delphi set.</summary>
[Flags, FlagsOf(typeof(MagicSphere))]
public enum MagicSpheres : ushort
{
    None = 0,
    Cosmos = 1 << 0,
    Life = 1 << 1,
    Death = 1 << 2,
    Earth = 1 << 3,
    Air = 1 << 4,
    Fire = 1 << 5,
    Water = 1 << 6,
    Secret = 1 << 7,
}

/// <summary>The conversions between a single <see cref="MagicSphere"/> and its flag in <see cref="MagicSpheres"/>.</summary>
public static class MagicSphereConversions
{
    extension(MagicSphere value)
    {
        /// <summary>The flag of the value. A value outside the members' ordinals has no flag, as it is in no Delphi set.</summary>
        public MagicSpheres ToFlag() => value is >= MagicSphere.Cosmos and <= MagicSphere.None ? (MagicSpheres)(1U << (int)value) : MagicSpheres.None;

        /// <summary>The opposing sphere. A leader never has picks in both. The other spheres have none.</summary>
        public MagicSphere? Opposite => value switch
        {
            MagicSphere.Life => MagicSphere.Death,
            MagicSphere.Death => MagicSphere.Life,
            MagicSphere.Earth => MagicSphere.Air,
            MagicSphere.Air => MagicSphere.Earth,
            MagicSphere.Fire => MagicSphere.Water,
            MagicSphere.Water => MagicSphere.Fire,
            MagicSphere.Cosmos or MagicSphere.Secret or MagicSphere.None or _ => null,
        };
    }
}
