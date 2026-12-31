// Translated from AoWE.pas.

namespace Aow.Game.Magic.Abilities;

public enum DurationMode : byte
{
    None = 0,
    Day = 1,
    CombatTurn = 2,
    EntireCombat = 3
}

/// <summary>What a duration mode means for the abilities that last.</summary>
internal static class DurationModeRules
{
    extension(DurationMode durationMode)
    {
        /// <summary>The end of a battle takes the ability away.</summary>
        public bool EndsWithCombat => durationMode is DurationMode.CombatTurn or DurationMode.EntireCombat;
    }
}
