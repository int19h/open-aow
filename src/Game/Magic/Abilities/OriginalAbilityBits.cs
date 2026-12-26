namespace Aow.Game.Magic.Abilities;

/// <summary>
/// The stored form of an ability set in the original: a count of bits, and one bit for each
/// ability at its original number.
/// </summary>
internal static class OriginalAbilityBits
{
    /// <summary>One more than the highest number in the set, and 0 for an empty set.</summary>
    public static int CountFor(AbilitySet abilities) => abilities.LastOrDefault() is { } last ? last.CatalogPosition.Slot + 1 : 0;

    /// <summary>The bytes for <paramref name="count"/> bits. An ability at or past the count is left out.</summary>
    public static byte[] Write(AbilitySet abilities, int count)
    {
        byte[] bits = new byte[(count + 7) >>> 3];
        foreach (Ability ability in abilities)
        {
            int slot = ability.CatalogPosition.Slot;
            if (slot < count)
            {
                bits[slot >> 3] |= (byte)(1 << (slot & 0b0111));
            }
        }

        return bits;
    }

    /// <summary>
    /// The abilities of the bits below <paramref name="count"/>. A bit that no registered ability has
    /// is left out, as the original clears it after a load. A bit at or past the count is no ability,
    /// and it does not become one later (deviations.md, section 280).
    /// </summary>
    public static AbilitySet Read(ReadOnlySpan<byte> bits, int count, AbilityControl abilities)
    {
        List<Ability> found = [];
        for (int slot = 0; slot < count; slot++)
        {
            if ((bits[slot >> 3] & (1 << (slot & 0b0111))) != 0 && abilities.FindAbility(AbilityId.FromInt32(slot)) is { } ability)
            {
                found.Add(ability);
            }
        }

        return AbilitySet.CreateRange(found);
    }
}
