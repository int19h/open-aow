namespace Aow.Game.Session;

// The integer of a player mask is built only while a file is read or written.
internal static class PlayerSets
{
    internal static int Mask(IReadOnlySet<PlayerId> players, int bitCount)
    {
        int mask = 0;
        foreach (PlayerId player in players)
        {
            int bit = player.Value - 1;
            if ((uint)bit < (uint)bitCount)
            {
                mask |= 1 << bit;
            }
        }

        return mask;
    }

    internal static void Fill(SortedSet<PlayerId> players, int mask, int bitCount)
    {
        players.Clear();
        uint bits = unchecked((uint)mask);
        for (int bit = 0; bit < bitCount; bit++)
        {
            if ((bits & (1u << bit)) != 0)
            {
                _ = players.Add(PlayerId.FromInt32(bit + 1));
            }
        }
    }

    internal static bool Contains(SortedSet<PlayerId> players, PlayerId? player, int bitCount)
        => Seat(player, bitCount) is PlayerId seat && players.Contains(seat);

    internal static void Store(SortedSet<PlayerId> players, PlayerId? player, bool included, int bitCount)
    {
        if (Seat(player, bitCount) is not PlayerId seat)
        {
            return;
        }

        _ = included ? players.Add(seat) : players.Remove(seat);
    }

    // Player 1 is bit 0. A number outside the field has no bit, and the set stays as it is.
    private static PlayerId? Seat(PlayerId? player, int bitCount)
    {
        int bit = PlayerIdExtensions.ToOriginal(player) - 1;
        return (uint)bit < (uint)bitCount ? player : null;
    }
}
