using System.Globalization;
using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Events;
using Aow.Game.Units;
using Aow.Game.World.Map;

namespace Aow.Game.Seats;

/// <summary>What an army or a town of the independents asks for, as the rules of the game give it for the units that the seat detects.</summary>
/// <param name="Gold">The price, 0 for units that join for nothing.</param>
/// <param name="Joiners">The units that join. A town with nobody inside has none.</param>
internal sealed record SeatTerms(int Gold, IReadOnlyList<SeatUnit> Joiners)
{
    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("SeatTerms does not support identity hashing on the game thread (issue 417).");
}

/// <summary>
/// What the window of a talk said on a day when it was not what the view said. Units that the seat does not detect
/// change the price or the answer, and a player learns that only from the window.
/// </summary>
/// <param name="Contact">The number of the army that said it, or null for a town.</param>
/// <param name="Site">The number of the town that said it, or null for an army.</param>
/// <param name="Gold">The price of the window, or null when nobody wanted to talk.</param>
public sealed record SeatAsking(int? Contact, int? Site, int Day, int? Gold)
{
    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("SeatAsking does not support identity hashing on the game thread (issue 417).");
}

/// <summary>Whom a talk is for, with the price and the units that the view named.</summary>
/// <param name="Name">The name that the view shows.</param>
/// <param name="Place">The field that the units walk to after the agreement.</param>
/// <param name="Contact">The number of the army, or null for a town.</param>
/// <param name="Site">The number of the town, or null for an army.</param>
internal sealed record SeatParley(string Name, MapCoordinate Place, int? Contact, int? Site, int Gold, IReadOnlyList<SeatUnit> Joiners)
{
    /// <summary>Why this talk is not the one of the view anymore, or null when it is.</summary>
    public string? FindChange(SeatScout scout)
    {
        bool isThere = Contact is { } number
            ? scout.FindContact(number) is { IsSeen: true } contact && contact.Place == Place
            : scout.FindSite(Site) is { IsSeen: true };
        return !isThere
            ? SeatText.TargetIsGone
            : FindTerms(scout) is not { } terms
            ? SeatText.NobodyTalks
            : terms.Gold != Gold
            ? Format(SeatText.PriceIsDifferent, terms.Gold, Gold)
            : !Joiners.All(terms.Joiners.Contains)
            ? SeatText.OtherUnitsJoin
            : Gold > scout.Player.Gems ? Format(SeatText.NotEnoughGold, Gold, scout.Player.Gems) : null;
    }

    /// <summary>What the agreement brought, or null while nobody joined. It names everybody, also a unit that hid from the offer.</summary>
    public SeatProgress? FindOutcome(SeatScout scout)
    {
        IReadOnlyList<SeatUnit> joined = scout.FindJoined();
        bool hasJoined = Site is null ? joined.Count != 0 : scout.FindSite(Site) is { } site && scout.FindOwnStructure(site.Place) is not null;
        IEnumerable<string> names = joined.Select(static unit => unit.Name);
        return hasJoined ? SeatProgress.Done(Format(SeatText.TalkDone, string.Join(", ", values: Site is null ? names : names.Prepend(Name)), Gold)) : null;
    }

    private SeatTerms? FindTerms(SeatScout scout) => Contact is { } number ? scout.FindTerms(scout.FindContact(number)!) : scout.FindTerms(scout.FindSite(Site)!);

    private static string Format(string text, params object[] arguments) => string.Format(CultureInfo.InvariantCulture, format: text, args: arguments);

    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("SeatParley does not support identity hashing on the game thread (issue 417).");
}

/// <summary>Talks to independents that are ready to join and pays what they ask.</summary>
/// <param name="takesIceRisk">Whether the units can end the day on magic ice that melts under them.</param>
internal sealed class SeatTalkOffer(string handle, string subject, SeatParley parley, IReadOnlyList<SeatUnit> units, bool takesIceRisk = false) : SeatErrandOffer(handle)
{
    public override IReadOnlyList<SeatUnit> Units => units;

    public override string Subject => subject;

    public SeatParley Parley => parley;

    public bool TakesIceRisk => takesIceRisk;

    public override string Describe(IReadOnlyList<SeatUnit> units) => Format(SeatText.TalkDescription, parley.Name, string.Join(", ", values: units.Select(static unit => unit.Name)), parley.Gold);

    internal override string? Refusal(SeatScout scout, IReadOnlyList<SeatUnit> units)
        => SeatUnits.Find(scout.Map, seat: scout.Seat, units: units) is not { Sprite.Army: var army, Units: var selection }
            ? SeatText.UnitsAreGone
            : parley.FindChange(scout) ?? SeatUnits.ApproachProblem(scout, army: army, units: selection, target: parley.Place)
                ?? (takesIceRisk ? null : SeatIceRules.ApproachProblem(scout, army: army, group: selection, target: parley.Place));

    // The units also take their place there. The game forgets that step in a save, and the errand makes it up.
    internal override SeatProgress? FindEffect(SeatScout scout, IReadOnlyList<SeatUnit> units) => scout.FindUnits(units) == parley.Place ? parley.FindOutcome(scout) : null;

    private protected override SeatErrand CreateErrand(SeatScout scout, IReadOnlyList<SeatUnit> units, bool isResumed)
        => new SeatTalk(scout, parley: parley, journey: SeatMarch.TakeJourney(scout, units: units, target: new SeatTarget(parley.Name, Place: parley.Place), isResumed: isResumed, takesIceRisk: takesIceRisk));
}

/// <summary>
/// Walks to the field beside the independents, hears what they ask, and agrees when it is what the view said. Any other
/// answer ends the talk like the window that a player closes: it costs nothing, and nobody fights.
/// </summary>
internal sealed class SeatTalk(SeatScout scout, SeatParley parley, SeatJourney journey) : SeatApproach(scout, target: parley.Place, journey: journey)
{
    private bool _hasAgreed;
    private bool _hasEntered;

    public override bool CanBreakOff => !_hasAgreed;

    public override SeatProgress Next()
        => parley.FindOutcome(Scout) is { } outcome
            ? Enter() ? SeatProgress.Running() : outcome
            : _hasAgreed ? SeatProgress.Stopped(SeatText.NobodyJoined) : base.Next();

    // The units that talked move to those who joined. The game does it with the agreement, and after a load of a save
    // from between the two it is left to do.
    private bool Enter()
    {
        if (_hasEntered || Scout.FindUnits(Journey.Group.Units) is not { } place || SeatScout.Distance(place, second: parley.Place) != 1)
        {
            return false;
        }

        _hasEntered = true;
        (ArmyHexSprite sprite, TroopSelection units) = SeatUnits.Find(Scout.Map, seat: Scout.Seat, units: Journey.Group.Units)!.Value;
        return ArmyHexSprite.MoveArmyMapCoordinate(sprite, units: units, parley.Place.X, parley.Place.Y, mapLevel: parley.Place.MapLevel, force: false);
    }

    private protected override SeatStop? FindStop(SeatLand land) => parley.FindChange(Scout) is { } change ? new SeatStop(SeatStopKind.Other, Text: change) : null;

    private protected override SeatProgress Act(ArmyHexSprite sprite, TroopSelection units, int cost)
    {
        MapCoordinate place = parley.Place;
        (NegotiateRequestEventLog request, bool isAccepted) = ArmyNegotiateMoveTokenEvent.CreateRequest(Scout.Seat, armyHexSprite: sprite, units: units, place.X, place.Y, mapLevel: place.MapLevel, movePoints: cost);
        if (!isAccepted || request.Gold != parley.Gold)
        {
            Scout.NoteAsking(new SeatAsking(parley.Contact, Site: parley.Site, Day: Scout.Map.Day, Gold: isAccepted ? request.Gold : null));
            return SeatProgress.Stopped(isAccepted ? Text(SeatText.PriceIsDifferent, request.Gold, parley.Gold) : SeatText.NobodyTalks);
        }

        _hasAgreed = true;
        Scout.MarkAgreement();
        return request.Accept() is { IsAllowed: false } verdict ? SeatProgress.Stopped(verdict.Text ?? SeatText.NobodyJoined) : SeatProgress.Running();
    }
}
