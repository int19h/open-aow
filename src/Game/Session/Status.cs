// Translated from AoWE.pas.

namespace Aow.Game.Session;

public enum Status : byte
{
    Hostile = 0,
    Wary = 1,
    Neutral = 2,
    Polite = 3,
    Friendly = 4
}

/// <summary>The side that a relation of a race takes. A neutral race takes none.</summary>
internal static class StatusSides
{
    extension(Status relation)
    {
        /// <summary>The race likes the other side: it joins, and it does not rebel.</summary>
        public bool IsWellDisposed => relation is Status.Polite or Status.Friendly;

        /// <summary>The race dislikes the other side: it rebels, and it is a reason for war.</summary>
        public bool IsIllDisposed => relation is Status.Hostile or Status.Wary;
    }
}
