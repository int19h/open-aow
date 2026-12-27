namespace Aow.Game.Saves;

/// <summary>
/// The orders of <see cref="Commands.HeroUpdateTokenEvent"/>, keyed by its mode. The event keeps
/// two numbers, and the mode says what they are.
/// </summary>
public sealed class HeroUpdateCases : KindCases
{
    public override IEnumerable<string> Members => ["Mode", "ItemId", "Parameter"];

    public override IReadOnlyDictionary<string, long> Written(long key, IReadOnlyDictionary<string, long> stored) => stored;
}
