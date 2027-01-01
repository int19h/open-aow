using System.Globalization;

namespace Aow.Game.Magic.Abilities;

internal static class DurationText
{
    internal static string FormatTurnsLeftString(GameEngine engine, int turns)
        => AbilityRules.Format(engine.TranslatePlural(GameText.TurnsLeftFormat, count: turns), arguments: [turns.ToString(CultureInfo.InvariantCulture)]);

    internal static string FormatDaysLeftString(GameEngine engine, int days)
        => AbilityRules.Format(engine.TranslatePlural(GameText.DaysLeftFormat, count: days), arguments: [days.ToString(CultureInfo.InvariantCulture)]);

    internal static string FormatTurnsString(GameEngine engine, int turns)
        => AbilityRules.Format(engine.TranslatePlural(GameText.TurnsFormat, count: turns), arguments: [turns.ToString(CultureInfo.InvariantCulture)]);

    /// <summary>The label of a duration that the game cannot tell.</summary>
    internal static string FormatUnknownTurnsString(GameEngine engine)
        => AbilityRules.Format(engine.TranslatePlural(GameText.TurnsFormat, count: null), arguments: ["?"]);
}
