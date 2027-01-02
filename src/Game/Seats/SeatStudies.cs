using Aow.Game.Magic.Spells;
using Aow.Game.Session;

namespace Aow.Game.Seats;

/// <summary>What a view says about the research of the seat, as the spell book shows it: the spell that the power goes into, or the ones to choose from.</summary>
internal static class SeatStudies
{
    public static string Read(SeatScout scout, List<SeatOffer> offers)
    {
        PlayerMagicControl magic = scout.Player.MagicControl;
        int power = magic.GetNetPowerToResearch();
        string share = SeatView.Line($"power {magic.GetNetPower()}, {magic.ResearchPercentage} percent of it for research");
        if (magic.ResearchSpellId is { } running)
        {
            return SeatView.Line($"Research: {scout.Map.Engine.GamePack.SpellControl[running].SpellName}, {magic.ResearchPointsLeft} points left, {TurnsText(magic.GetResearchTurnsLeft())}, {share}.");
        }

        Spell[] spells = [.. SpellsFor(magic)];
        if (spells.Length == 0)
        {
            return $"Research: nothing to learn now, {share}.";
        }

        foreach (Spell spell in spells)
        {
            offers.Add(new SeatStudyOffer(HandleOf(spell), spell: spell.SpellId.Value, spellName: spell.SpellName));
        }

        string choices = string.Join("; ", values: spells.Select(spell => SeatView.Line($"{HandleOf(spell)} {spell.SpellName}, {spell.MagicSphere} level {spell.SpellLevel} {spell.SpellType}, {spell.ResearchCost} points, {TurnsText(magic.ResearchTurns(power, points: spell.ResearchCost))}")));
        return $"Research: none, {share}, and it becomes mana. Learn one of these: {choices}";
    }

    public static IEnumerable<Spell> SpellsFor(PlayerMagicControl magic)
    {
        SpellList spells = new();
        magic.ListResearchSpells(spells, spellTypes: SpellTypes.Combat | SpellTypes.Unit | SpellTypes.Global);
        return Enumerable.Range(0, count: spells.Count).Select(index => spells[index]!);
    }

    private static string HandleOf(Spell spell) => SeatView.Line($"{SeatStudyOffer.SubjectName}.{spell.SpellId.Value}");

    private static string TurnsText(int turnCount) => turnCount == PlayerMagicControl.UnavailableResearchTurns ? "never with this power" : SeatView.Line($"{turnCount} days");
}

/// <summary>Chooses the spell that the seat learns next.</summary>
internal sealed class SeatStudyOffer(string handle, int spell, string spellName) : SeatOffer(handle)
{
    public const string SubjectName = "R";

    public override string Subject => SubjectName;

    public int Spell => spell;

    public string SpellName => spellName;

    public override string Describe(IReadOnlyList<SeatUnit> units) => Format(SeatText.StudyDescription, spellName);

    internal override string? Refusal(SeatScout scout, IReadOnlyList<SeatUnit> units)
        => scout.Player.MagicControl.ResearchSpellId is { } running
            ? Format(SeatText.SpellIsRunning, scout.Map.Engine.GamePack.SpellControl[running].SpellName)
            : SeatStudies.SpellsFor(scout.Player.MagicControl).Any(known => known.SpellId.Value == spell) ? null : SeatText.SpellIsNotOffered;

    internal override SeatProgress Start(SeatScout scout, IReadOnlyList<SeatUnit> units) => Started(scout.Player.MagicControl.ResearchSpell(SpellId.FromInt32(spell)));

    internal override SeatProgress? FindEffect(SeatScout scout, IReadOnlyList<SeatUnit> units) => Ended(scout.Player.MagicControl.ResearchSpellId?.Value == spell);
}
