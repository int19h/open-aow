namespace Aow.Game.Seats;

/// <summary>
/// The line of a view about everything that stands still until the seat gives an order. It comes from the offers of the
/// same view, so it names no order that the view does not have.
/// </summary>
internal static class SeatNeeds
{
    private const int LongestNameList = 8;

    /// <param name="readyCasts">The orders for the spells that are ready.</param>
    /// <param name="idleArmies">The armies with units that have no order.</param>
    public static string? Read(IReadOnlyList<SeatOffer> offers, IReadOnlyList<string> readyCasts, IReadOnlyList<string> idleArmies)
    {
        string[] questions =
        [
            .. readyCasts,
            .. offers.Where(static offer => offer is SeatHireOffer or SeatLevelOffer or SeatSearchOffer or SeatPickOffer).Select(static offer => offer.Handle),
            .. offers.OfType<SeatAnswerOffer>().Where(static offer => offer.IsYes).Select(static offer => $"{offer.Subject}.yes or .no"),
            .. offers.OfType<SeatStudyOffer>().Take(1).Select(static _ => $"{SeatStudyOffer.SubjectName} your research"),
        ];
        string[] parts =
        [
            .. questions.Length == 0 ? Array.Empty<string>() : [$"Waits for your order: {string.Join(", ", values: questions)}."],
            .. ListOf("Towns that build nothing", names: [.. offers.OfType<SeatBuildOffer>().Select(static offer => offer.Subject).Distinct()]),
            .. ListOf("Armies without an order, they stay", names: idleArmies),
        ];
        return parts.Length == 0 ? null : string.Join(' ', values: parts);
    }

    private static IEnumerable<string> ListOf(string title, IReadOnlyList<string> names)
        => names.Count == 0 ? [] : [$"{title}: {string.Join(", ", values: names.Take(LongestNameList))}{(names.Count > LongestNameList ? SeatView.Line($" and {names.Count - LongestNameList} more") : "")}."];
}
