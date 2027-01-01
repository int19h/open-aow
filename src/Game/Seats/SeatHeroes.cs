using System.Text.Json.Serialization;
using Aow.Game.Commands;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;

namespace Aow.Game.Seats;

/// <summary>
/// What a view says about heroes: the ones who offer to join for gold, and the own ones whose new level waits for a
/// choice. The game asks both questions in a window at the start of a turn. A seat that does not answer them leaves
/// them open, as a player does who closes the window.
/// </summary>
internal static class SeatHeroes
{
    /// <summary>The offer of a hero to the seat with the facts of its window, or null when it is over.</summary>
    public static HeroJoinEventLog? FindInvitation(SeatScout scout, int hero)
        => InvitationsOf(scout).FirstOrDefault(invitation => invitation.FirstUnitId == hero);

    /// <summary>The own hero who can spend skill points now, or null.</summary>
    public static Hero? FindLearner(SeatScout scout, int hero) => LearnersOf(scout).FirstOrDefault(learner => learner.UnitId == hero);

    public static void Read(SeatScout scout, List<string> lines, List<SeatOffer> offers)
    {
        foreach (HeroJoinEventLog invitation in InvitationsOf(scout))
        {
            Hero hero = HeroOf(scout, invitation: invitation)!;
            string company = string.Join(", ", values: hero.ArmyOwner!.Units.Where(troop => troop != hero && invitation.SelectedUnits.Contains(troop.UnitId)).Select(static troop => troop.GetName()));
            string subject = SeatView.Line($"H{hero.UnitId}"), handle = $"{subject}.hire";
            bool isAffordable = invitation.Gold <= scout.Player.Gems;
            lines.Add(SeatView.Line($"{(isAffordable ? handle : subject)} {hero.GetName()} offers to join for {invitation.Gold} gold at {SeatView.PlaceText(hero.Location)}{(company.Length == 0 ? "" : $" with {company}")}{(isAffordable ? "" : ", you cannot pay now")}. {FactsOf(hero)}"));
            if (isAffordable)
            {
                offers.Add(new SeatHireOffer(handle, subject: subject, hero: hero.UnitId, heroName: hero.GetName(), gold: invitation.Gold));
            }
        }

        foreach (Hero hero in LearnersOf(scout))
        {
            IReadOnlyList<SeatSkill> skills = SeatSkill.ListFor(hero);
            if (skills.Count == 0)
            {
                continue;
            }

            string subject = SeatView.Line($"H{hero.UnitId}"), handle = $"{subject}.level";
            string choices = string.Join("; ", values: skills.Select(static (skill, index) => SeatView.Line($"{index} {skill.Name} {skill.Cost}")));
            lines.Add(SeatView.Line($"{handle} {hero.GetName()} has {hero.GetSkillPoints()} skill points to spend today. {FactsOf(hero)} Order \"choices\": [0, 0] takes number 0 twice. Number, name, points: {choices}"));
            offers.Add(new SeatLevelOffer(handle, subject: subject, hero: hero.UnitId, heroName: hero.GetName(), skills: skills, chosen: []));
        }
    }

    private static IEnumerable<HeroJoinEventLog> InvitationsOf(SeatScout scout)
    {
        EventLogbook logbook = scout.Player.EventLogbook;
        return Enumerable.Range(0, count: logbook.Count).Select(index => logbook[index]).OfType<HeroEmergeEventLog>().Select(static log => log.CreateHeroJoinEventLog()).OfType<HeroJoinEventLog>()
            .Where(invitation => HeroOf(scout, invitation: invitation)?.ArmyOwner is not null && invitation.SelectedUnits.Contains(invitation.FirstUnitId))
            .DistinctBy(static invitation => invitation.FirstUnitId).OrderBy(static invitation => invitation.FirstUnitId);
    }

    private static Hero? HeroOf(SeatScout scout, HeroJoinEventLog invitation) => scout.Map.UnitControl.FindUnitInPlay<Hero>(invitation.FirstUnitId);

    private static IEnumerable<Hero> LearnersOf(SeatScout scout)
        => scout.Player.Armies.SelectMany(static army => army.Units).OfType<Hero>().Where(static hero => hero.UpgradePending).OrderBy(static hero => hero.UnitId);

    // The values and the skills of the unit window.
    private static string FactsOf(Hero hero)
    {
        string skills = string.Join(", ", values: hero.OwnAbilities.Where(ability => ability.AbilityId != AbilityId.Walking && hero.GetInherentAbility(ability.AbilityId)).OrderBy(static ability => ability.AbilityId).Select(ability => ability.GetName(hero)));
        return SeatView.Line($"Level {hero.GetLevel()}, HP {hero.GetHitPoints()}/{hero.Hits} attack {hero.GetAttack()} defense {hero.GetDefense()} damage {hero.GetDamage()} resistance {hero.GetResistance()} movement {hero.Moves}{(skills.Length == 0 ? "" : $", {skills}")}.");
    }
}

/// <summary>Takes a hero who offers to join, with everybody who comes along, for the gold that the window asks.</summary>
internal sealed class SeatHireOffer(string handle, string subject, int hero, string heroName, int gold) : SeatOffer(handle)
{
    public override string Subject => subject;

    public int Hero => hero;

    public string HeroName => heroName;

    public int Gold => gold;

    public override string Describe(IReadOnlyList<SeatUnit> units) => Format(SeatText.HireDescription, heroName, gold);

    internal override string? Refusal(SeatScout scout, IReadOnlyList<SeatUnit> units)
        => SeatHeroes.FindInvitation(scout, hero: hero) is not { } invitation
            ? SeatText.HeroIsGone
            : invitation.Gold != gold
            ? Format(SeatText.PriceIsDifferent, invitation.Gold, gold)
            : gold > scout.Player.Gems ? Format(SeatText.NotEnoughGold, gold, scout.Player.Gems) : null;

    internal override SeatProgress Start(SeatScout scout, IReadOnlyList<SeatUnit> units)
    {
        scout.MarkAgreement();
        return SeatHeroes.FindInvitation(scout, hero: hero)!.Accept() is { IsAllowed: false } verdict ? SeatProgress.Refused(verdict.Text ?? SeatText.NobodyJoined) : SeatProgress.Running();
    }

    internal override SeatProgress? FindEffect(SeatScout scout, IReadOnlyList<SeatUnit> units)
        => scout.FindJoined() is var joined && joined.Any(unit => unit.Id == hero)
            ? SeatProgress.Done(Format(SeatText.TalkDone, string.Join(", ", values: joined.Select(static unit => unit.Name)), gold))
            : null;
}

/// <summary>What a skill of a new level changes.</summary>
internal enum SeatSkillKind
{
    Attack,
    Defense,
    Damage,
    Resistance,
    HitPoints,
    Movement,
    Ability,
}

/// <summary>One choice of a new level: a value that grows by one, or an ability.</summary>
/// <param name="Cost">The skill points that it costs as the first choice.</param>
/// <param name="Ability">The number of the ability, or null for a value.</param>
internal sealed record SeatSkill(string Name, int Cost, SeatSkillKind Kind, int? Ability = null)
{
    private static readonly (SeatSkillKind Kind, string Name)[] s_values =
    [
        (SeatSkillKind.Attack, SeatText.AttackSkill),
        (SeatSkillKind.Defense, SeatText.DefenseSkill),
        (SeatSkillKind.Damage, SeatText.DamageSkill),
        (SeatSkillKind.Resistance, SeatText.ResistanceSkill),
        (SeatSkillKind.HitPoints, SeatText.HitPointsSkill),
        (SeatSkillKind.Movement, SeatText.MovementSkill),
    ];

    /// <summary>The choices that the hero can pay now, as the window of the level offers them.</summary>
    public static IReadOnlyList<SeatSkill> ListFor(Hero hero)
    {
        int points = hero.GetSkillPoints();
        List<SeatSkill> skills = [];
        foreach ((SeatSkillKind kind, string name) in s_values)
        {
            using Hero edited = hero.Copy<Hero>(hero.Engine);
            if (new SeatSkill(name, Cost: 0, Kind: kind).Apply(edited))
            {
                skills.Add(new SeatSkill(name, Cost: points - edited.GetSkillPoints(), Kind: kind));
            }
        }

        foreach (Ability ability in AbilitiesFor(hero).Where(ability => ability.ExpandCost(hero) <= points))
        {
            skills.Add(new SeatSkill(ability.ExpandName(hero), Cost: ability.ExpandCost(hero), Kind: SeatSkillKind.Ability, Ability: ability.AbilityId.Value));
        }

        return skills;
    }

    /// <summary>Gives the skill to the copy of a hero.</summary>
    /// <returns>Whether the hero learned it. It fails at the highest value and without enough points.</returns>
    public bool Apply(Hero edited)
    {
        int points = edited.GetSkillPoints();
        switch (Kind)
        {
            case SeatSkillKind.Attack:
                edited.SetUnitAttack(edited.UnitAttack + 1);
                break;
            case SeatSkillKind.Defense:
                edited.SetUnitDefense(edited.UnitDefense + 1);
                break;
            case SeatSkillKind.Damage:
                edited.SetUnitDamage(edited.UnitDamage + 1);
                break;
            case SeatSkillKind.Resistance:
                edited.SetUnitResistance(edited.UnitResistance + 1);
                break;
            case SeatSkillKind.HitPoints:
                edited.SetUnitHits(edited.UnitHits + 1);
                break;
            case SeatSkillKind.Movement:
                edited.SetUnitMoves(edited.UnitMoves + 1);
                break;
            case SeatSkillKind.Ability:
                return AbilitiesFor(edited).FirstOrDefault(ability => ability.AbilityId.Value == Ability) is { } ability && ability.ExpandCost(edited) <= points && edited.ExpandAbility(ability.AbilityId);
            default:
                throw new InvalidOperationException($"{Kind} is no skill.");
        }

        return edited.GetSkillPoints() != points;
    }

    // The list of the window (AoWHeroUpgradeDlg.pas:170).
    private static IEnumerable<Ability> AbilitiesFor(Hero hero)
    {
        AbilityControl abilities = hero.Engine.GamePack.AbilityControl;
        return Enumerable.Range(1, count: abilities.Count - 1).Select(index => abilities[AbilityId.FromInt32(index)]).OfType<Ability>()
            .Where(ability => ability.CanExpand(hero) && ability.SelectionTypes.Contains(AbilitySelectionTypes.HeroUpgrade));
    }

    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("SeatSkill does not support identity hashing on the game thread (issue 417).");
}

/// <summary>Spends the skill points of a hero. The game takes one decision for each hero and day, so one order holds all of the choices.</summary>
internal sealed class SeatLevelOffer(string handle, string subject, int hero, string heroName, IReadOnlyList<SeatSkill> skills, IReadOnlyList<int> chosen) : SeatOffer(handle)
{
    public override string Subject => subject;

    public int Hero => hero;

    public string HeroName => heroName;

    public IReadOnlyList<SeatSkill> Skills => skills;

    /// <summary>The numbers of the choices in the order of the reply. An offer of a view has none.</summary>
    public IReadOnlyList<int> Chosen => chosen;

    [JsonIgnore]
    public override int ChoiceCount => skills.Count;

    public override SeatOffer Choose(IReadOnlyList<int> numbers) => new SeatLevelOffer(Handle, subject: subject, hero: hero, heroName: heroName, skills: skills, chosen: numbers);

    public override string Describe(IReadOnlyList<SeatUnit> units) => Format(SeatText.LevelDescription, heroName, string.Join(", ", values: chosen.Select(number => skills[number].Name)));

    internal override string? Refusal(SeatScout scout, IReadOnlyList<SeatUnit> units)
    {
        if (SeatHeroes.FindLearner(scout, hero: hero) is not { } learner)
        {
            return SeatText.NoLevelNow;
        }

        using Hero edited = learner.Copy<Hero>(learner.Engine);
        return chosen.Select(number => skills[number]).FirstOrDefault(skill => !skill.Apply(edited)) is { } failed ? Format(SeatText.SkillDoesNotFit, failed.Name, edited.GetSkillPoints()) : null;
    }

    internal override SeatProgress Start(SeatScout scout, IReadOnlyList<SeatUnit> units)
    {
        Hero learner = SeatHeroes.FindLearner(scout, hero: hero)!;
        using Hero edited = learner.Copy<Hero>(learner.Engine);
        foreach (int number in chosen)
        {
            _ = skills[number].Apply(edited);
        }

        scout.Map.TokenManager.GetTokenControl(scout.Seat).AddEvent(HeroUpgradeTokenEvent.Between(learner, edited: edited));
        return SeatProgress.Running();
    }

    internal override SeatProgress? FindEffect(SeatScout scout, IReadOnlyList<SeatUnit> units)
        => scout.Map.UnitControl.FindUnitInPlay<Hero>(hero) is { UpgradePending: false } learner ? SeatProgress.Done(Format(SeatText.PointsLeft, learner.GetSkillPoints())) : null;
}
