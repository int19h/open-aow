using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.Seats;

/// <summary>Every text of the seat orders (deviations.md section 363) for the player, the reader of the view and the status file.</summary>
public static class SeatText
{
    public const string PanelTitle = "Computer player with a model";
    public const string StepButton = "Step";
    public const string PauseButton = "Pause";
    public const string ResumeButton = "Resume";
    public const string TakeOverButton = "Take over";
    public const string ReasonLine = "\"{0}\"";
    public const string OrderLine = "{0}. {1}: {2}";
    public const string OrderLineWithReason = "{0}. {1}: {2}. {3}";
    public const string NoOrders = "No orders yet.";

    public const string Watching = "The game runs, or a window waits for an answer.";
    public const string Waiting = "The game waits for the orders of this seat.";
    public const string Paused = "Paused. Step runs one order, Resume runs them all.";
    public const string Running = "The orders run.";
    public const string TakenOver = "The player plays this seat. Resume gives it back.";
    public const string Over = "This seat plays no more.";
    public const string Unsupported = "The model does not play here.";
    public const string Closed = "The game left this map.";
    public const string MatchIsOver = "The match is over on day {0}: {1}.";

    public const string NoSuchSeat = "No human player has seat {0} on this map.";
    public const string SeatIsNotLocal = "Seat {0} does not play on this computer.";
    public const string OnlyClassicTurns = "A model plays only classic turns, one player after the other.";
    public const string OnlyLocalGames = "A model does not play in a network or email game.";
    public const string NoTurnTimer = "A model does not play with a turn timer.";
    public const string OtherHumanSeat = "Seat {0} is human too, and nobody plays it in this run.";

    public const string ReplyIsBroken = "The reply is not the expected JSON: {0}";
    public const string ReplyHasNoOrders = "The reply has no orders. Send END to end the turn.";
    public const string ReplyIsStale = "The reply is for request {0}, and the open request is {1}.";
    public const string NoOpenRequest = "none";
    public const string ReplyIsSecond = "Request {0} already has a reply.";
    public const string ReplyIsLate = "The reply for request {0} came too late. The game already went on without it.";
    public const string NoReplyInTime = "No orders came in {0} seconds. The game ends the turn of this seat.";
    public const string NoUsableReply = "{0} replies did not fit. The game ends the turn of this seat.";
    public const string DayIsFull = "The seat had {0} views on this day. The game ends its turn.";
    public const string NoRecordedReply = "The recorded decisions have no reply for request {0}. The view of this run is not the recorded one, or the record ends before it.";
    public const string RecordedTurnChanged = "The turn of request {0} has orders that were cancelled, for example by the player. The record does not hold what happened in their place.";
    public const string UnaskedReply = "The record has a reply for request {0} on day {1}, and this run never asked for it. The run is not the recorded one.";
    public const string NoRecordedSeat = "The record names no seat.";
    public const string UnknownOffer = "Order {0}: this view has no offer {1}.";
    public const string NoSuchOffer = "The view had no such offer, so nothing of this order ran.";
    public const string UnknownDescription = "The unknown order {0}";
    public const string TwiceOffered = "Order {0}: {1} is in the reply twice.";
    public const string NoUnitsExpected = "Order {0}: {1} takes no units.";
    public const string UnknownUnit = "Order {0}: {1} has no unit {2}, or it is named twice.";
    public const string UnitHasOrder = "Order {0}: unit {1} already has an order.";
    public const string NoChoicesExpected = "Order {0}: {1} takes no choices.";
    public const string UnknownChoice = "Order {0}: {1} needs choices, each a number from 0 to {2}.";
    public const string OrderIsAlone = "Order {0}: {1} has to be the only order of its reply.";
    public const string OrdersAfterEnd = "Order {0} comes after the end of the turn.";

    public const string StoppedByFailure = "An order before it failed.";
    public const string CancelledByPlayer = "The player gave an order.";
    public const string CancelledByTakeOver = "The player took over.";
    public const string CancelledByLeaving = "The player left this game.";
    public const string CancelledByTurn = "The turn ended before it.";
    public const string CancelledByEnd = "The match ended.";
    public const string NaturalIce = "on natural ice";
    public const string MagicIceWord = "magic ice";
    public const string MagicIce = $"on {MagicIceWord}";
    public const string IceLegend = "magic ice: it melts again at the start of a turn, and the units on it that neither swim nor fly drown. Your own ice holds for the night after you made it. The day here is the first one that can melt it, so leave the ice on the day before. An order with .risk can end a day on ice that melts.";
    public const string HarmlessIce = ", nobody of it drowns when it melts";
    public const string DeepIce = ", it does not melt under an army down here";
    public const string FrostIce = ", safe while {0} lives, else it can melt {1}";
    public const string IceMelts = " that can melt {0}";
    public const string IceMeltDay = "on day {0}";
    public const string IceOfUnknownAge = " of unknown age that can melt tonight";
    public const string Tonight = "tonight";
    public const string NightOnIce = "a night on ice that can melt";
    public const string AllDrown = "All units drown then";
    public const string UnitsDrown = "Units {0} drown then";
    public const string WayEndsOnIce = "The way ends day {0} at {1} on magic ice{2}. {3}.";
    public const string StaysOnIce = "Units that do not get in end day {0} at {1} on magic ice{2}. {3}.";
    public const string CityIsGone = "The place is not yours anymore.";
    public const string CityIsBusy = "The place already works.";
    public const string UnitIsNotOffered = "The place does not offer this unit anymore.";
    public const string CityRefuses = "The rules do not allow this work now.";
    public const string UnitIsNotInstalled = "The place has not installed this unit.";
    public const string NothingToStop = "Nothing is at work there.";
    public const string PlaceDoesNotBurn = "This place does not burn.";
    public const string NothingToRebuild = "No razed place is there that waits for a builder.";
    public const string UnitsAreGone = "The units are not together in one army anymore.";
    public const string TargetIsHidden = "The target is out of sight.";
    public const string TargetIsTaken = "Somebody holds the target, and a step does not attack or negotiate.";
    public const string TargetIsFull = "The army at the target has no room for the units.";
    public const string NoDirectStep = "These units cannot step there.";
    public const string NotEnoughMovement = "These units do not have enough movement left.";
    public const string OrderHadNoEffect = "The game did not carry out the order.";

    public const string UnitsAreApart = "Not all of the units are there anymore.";
    public const string WayIsBlocked = "Something holds the way.";
    public const string NoKnownWay = "No way over known land leads there now.";
    public const string WayIsLonger = "The way is longer than planned. The arrival is now on day {0}.";
    public const string StoppedByContact = "E{0} came near, at {1},{2}.";

    /// <summary>What became of that army before the next view, when its number has no line there.</summary>
    public const string ContactJoined = " It is a part of E{0} now.";
    public const string ContactFell = " It fell.";
    public const string TargetIsGone = "The target is not there anymore.";
    public const string TargetHasNewOwner = "The place has another owner now.";
    public const string TargetHasTreaty = "A treaty protects the target.";
    public const string PlaceIsRazed = "The place is razed.";
    public const string TargetIsStronger = "More units stand there than the view showed.";
    public const string CancelledOnTheWay = "The order was dropped on the way.";
    public const string JourneyStopped = "{0} stopped on the way to {1}. {2}";
    public const string Arrived = "Arrived at {0},{1}.";
    public const string DayEnds = "At {0},{1} tonight. Arrival on day {2}.";
    public const string BattleWon = "Won. {0} of {1} units live.";
    public const string BattleLost = "Lost. No unit of the group lives.";
    public const string BattleWithoutWinner = "{0}. The target is still there.";
    public const string BattleWithoutReport = "The battle has no winner";

    public const string NobodyTalks = "They do not want to talk to these units now.";
    public const string PriceIsDifferent = "They ask for {0} gold, and the order was for {1}. Nobody paid.";
    public const string OtherUnitsJoin = "Not the same units want to join now.";
    public const string NotEnoughGold = "They ask for {0} gold, and you have {1}.";
    public const string NobodyJoined = "Nobody joined.";
    public const string TalkDone = "Joined: {0}. Paid {1} gold.";

    public const string NotAtThePlace = "The units do not stand at the place.";
    public const string EverybodySearches = "The whole army searches. Name no units, and move others away first.";
    public const string NothingToSearch = "Nothing is left to search there.";
    public const string NobodyGuards = "Nobody guarded it.";
    public const string SearchWithoutWinner = "{0}. The guards are still inside.";
    public const string NothingFound = "Nothing was inside.";
    public const string ItemsFound = "Found {0}.";
    public const string ItemStays = "stays on the ground, no hero here has room";
    public const string PrisonersJoin = "The prisoners offered to join, and the default answer is yes: {0}.";
    public const string ItemsTaken = "Items: {0}.";
    public const string NoRoomForItems = "No hero of the army has room for what lies there.";
    public const string UnknownItems = "items, content unknown until an army of yours stands there";
    public const string SearchNote = "the whole army fights what is inside, guards unknown";

    public const string HeroIsGone = "The hero does not offer to join anymore.";
    public const string NoLevelNow = "The hero has no points to spend now. A hero takes one decision on the day of a new level.";
    public const string SkillDoesNotFit = "The hero cannot learn {0} with the {1} points left. Nothing is spent.";
    public const string PointsLeft = "{0} points are left for the next level.";
    public const string AttackSkill = "attack +1";
    public const string DefenseSkill = "defense +1";
    public const string DamageSkill = "damage +1";
    public const string ResistanceSkill = "resistance +1";
    public const string HitPointsSkill = "hit points +1";
    public const string MovementSkill = "movement +1";
    public const string SpellIsRunning = "You already learn {0}, and one spell runs at a time.";
    public const string SpellIsNotOffered = "You cannot learn this spell now.";

    public const string NeedsCarrier = "Unit {0} {1} has to come along. It carries these units there.";
    public const string PassengersNeedCarrier = "Unit {0} {1} carries the units that stay, so it does not go without them.";

    public const string BuildDescription = "Build {0} in {1}";
    public const string InstallDescription = "Let {0} install {1}";
    public const string WallDescription = "Build a wall around {0}";
    public const string UpgradeDescription = "Upgrade {0}";
    public const string MigrateDescription = "Bring {1} into {0}";
    public const string LootDescription = "Plunder {0}";
    public const string RazeDescription = "Burn {0} down";
    public const string RebuildDescription = "{0} builds {1} again";
    public const string StopWorkDescription = "Stop the work of {0}";
    public const string StepDescription = "Move {0} to {1},{2}";
    public const string GoDescription = "Send {0} to {1}";
    public const string AttackDescription = "Attack {0} with {1}";
    public const string TalkDescription = "Talk to {0} with {1} and pay {2} gold";
    public const string SearchDescription = "Search {0} with {1}";
    public const string GoalDescription = "{0}: {1} {2}";
    public const string GoalStands = "The goal stands. Each END works on it.";
    public const string NothingToExplore = "No way to an edge of the unknown land is left.";
    public const string GoalEnded = "The goal {0} of {1} has ended. {2}";
    public const string GoldLasts = ". The upkeep is above the income, and the gold pays it for {0} more days.";
    public const string GoldIsShort = ". The gold does not pay the upkeep of the next day. Each such day lowers the morale of all your units, and units with low morale desert. The first paid day ends that.";
    public const string GoalIsClosed = "This goal ended today for these units. {0} Give them another order, or leave them where they are.";
    public const string GoalReached = "It is reached.";
    public const string GoalGroupIsGone = "No unit of the group is left.";
    public const string GoalLostUnits = "Another order took its units.";
    public const string GoalWasHalted = "You ended it.";
    public const string StopIsOld = "{0} That is so on {1} days in a row.";
    public const string GarrisonGrew = "{0} units stand in the place now.";
    public const string YesDescription = "Say yes to {0}: {1}";
    public const string NoDescription = "Say no to {0}: {1}";
    public const string ProposalIsOver = "This proposal has an answer already, or it is over.";
    public const string OvertureIsOver = "The diplomacy window does not have this for this player anymore.";
    public const string NobodyPassesWalls = "no unit for its walls";

    /// <summary>The same for units that only shoot or cast over walls.</summary>
    public const string NobodyPassesEmptyWalls = "no unit for its walls while nobody is inside";

    public const string FewPassWalls = "only {0} of {1} units get at somebody behind its walls";
    public const string OneOfferEachDay = "You made an offer today, and a player takes one each day";
    public const string AnswerComes = "The answer comes before your next turn.";
    public const string TakeDescription = "Pick up the items at {0},{1}";
    public const string HireDescription = "Take {0} for {1} gold";
    public const string LevelDescription = "Teach {0}: {1}";
    public const string StudyDescription = "Learn {0}";
    public const string CastDescription = "Cast {0}";
    public const string CastOnDescription = "Cast {0} on {1}";
    public const string PrepareDescription = "Prepare {0}";
    public const string StopCastDescription = "Give up {0}";
    public const string PowerDescription = "Use {0} percent of the power for research";
    public const string CasterIsGone = "The hero who casts is not on the map anymore.";
    public const string SpellIsUnknown = "You do not have this spell now.";
    public const string SpellIsRefused = "The hero cannot cast this spell now.";
    public const string SpellTargetIsGone = "The target is out of sight, out of reach or not fit for this spell anymore.";
    public const string OwnUnitsAreNear = "Your own units stand too near to the target, and the spell harms them too.";
    public const string NoSuchPreparation = "The hero does not prepare this spell.";
    public const string ManaLeft = "{0} mana left.";
    public const string SpellIsPrepared = "Ready in {0} days. Nobody casts it by itself. Then a second order does.";
    public const string UpkeepIsAbove = ". The upkeep is {0} gold a day above the income.";
    public const string UpkeepIsNear = ". After the upkeep {0} gold a day stay";
    public const string UpkeepIsNearer = ", and {0} once the units that you build now are ready";
    public const string Unrest = ", unrest: each day it leaves you with a chance of {0}%, a strong garrison, walls and upgrades lower that";
    public const string NoSpellTarget = " without a target";
    public const string DismissNote = "To dismiss a unit for good: {0} gold a day.";
    public const string DismissDescription = "Dismiss {0}";
    public const string UnitStays = "The unit is not yours anymore, or it cannot leave you now.";
    public const string LastUnitStays = "The unit is the last one of its army, and it holds its place.";
    public const string UpkeepNow = "Income {0}, upkeep {1} now.";
    public const string NotesTitle = "Your notes: ";
    public const string SurrenderDescription = "Give the game up";
    public const string SurrenderNote = "gives the game up, a defeat. It is the only order of its reply.";
    public const string HaltDescription = "Stop the way to {0}";
    public const string EndDescription = "End the turn";

    // The first lines of each view. They tell the reader what to do and how to answer.
    public const string Goal = "Play one classic turn. {0} Scout for towns and take them. Avoid blind attacks. Leave a garrison.";
    public const string WithLeader = "You lose the game when your leader dies. A strong army around him counts.";
    public const string WithoutLeader = "This map has no leader for you, and you lose with your last army.";
    public const string NoCaster = "No unit of yours can cast now.";
    public const string ReplyForm = "Reply with JSON: {\"request\": \"the request id\", \"orders\": [{\"offer\": \"a name from this view\"}, {\"offer\": \"another name\", \"units\": [1]}, {\"offer\": \"END\"}], \"why\": \"one sentence\", \"notes\": \"your plan\"}. Your notes come back in each view, at most 400 characters. Without new notes the old ones stay.";
    public const string OrderRules = "Orders run in this order. Each offer and each unit has one order at most. Without units the whole army goes. A go order lasts until the arrival: END walks its next part each day. It stops, and the turn stays open, when an enemy comes near or the way changes. Only an attack or a search starts a fight, a fast battle. END ends the turn. Without END a new view follows.";

    public const string MatchEnds = "The match ends after day {0}. Without a winner the score is the mean of two shares among the players who are still in the game: your share of their towns and of the value of their units.";

    public const string UnknownTown = "Town";
    public const string Independents = "Independents";
    public const string You = "you";
    public const string NewsTitle = "News: ";
    public const string NoWarYet = "no war with {0} yet";

    public const string LeaderMark = "Leader ";
    public const string Legend = "Offset x,y,level. News: what the game told you since your last view. S your towns, numbered like the places P: builds unit gold/upkeep/days. pays: gold or power for you each day. At a place that is not yours it is what you get once you own it without any work there, as you saw it last, and about when that can change out of sight. Power becomes mana and research. A town pays 5 for each part of its size and 2 for each crop field, a farm 2 for each field. A town or a guild without work pays a quarter more. Walls: a battle needs a unit that gets past them or breaks them, such as a ram or a catapult, or one that shoots or casts at somebody inside. The others fight only who comes out. E foreign armies: unit/HP, sums of HP, attack and defense. ready to talk: independents that join without a fight for that gold. talk: pays and takes them, offered when you can pay. search: a second order once the army stands on a ruin. Prisoners join, and a hero with a free place takes the items. H heroes: hire takes one for that gold, level spends its points, both today. R research. M splits your power between mana and research from the next day on. C your heroes who cast: the best casts on the map now, with target, price and effect. A cast takes the points of the hero for today, also for his battles. ready in days: the hero pays the mana at once and casts nothing else until it is cast. A fast battle casts by itself. P places. I items on the ground, pick picks them up. D proposals of other players: yes or no, both today. L the other players that you met. An offer with G or M adds that gold or mana. You pay at once, and a refusal gives it back. They answer before your next turn. One offer to a player each day. war starts at once, and a player with a treaty can only be attacked after it. goals to choose: none of them runs before you order it. A group works on its goal with each END until stop or another order for it. take goes to the place and attacks who is in it, hold goes there and stays, explore goes from edge to edge. A goal keeps the turn open once a day when an enemy comes near or more units are in the place than your last view showed. It ends when it is reached, when waiting does not help, or when the same thing stops it on 3 days in a row, and the next view says so. U edges of the land that you never saw. A your armies, numbered after their oldest unit: unit number, Leader for your leader, name/HP/movement left. steps: neighbor 1 to 6 clockwise from north, field, cost, ? unseen. harms: what takes HP of these units on the field. go: arrival and field tonight. reach: armies without a treaty, seen in the last 3 days, that can walk over known land to your field of tonight or your town, d with the day of an old sighting. Older sightings, hidden units and enemies that you never saw are not in it. unseen: fields within 10 steps of it, about the walk of one day, that you do not see now, left out for none. An army that you never saw can come from there. Danger: the armies that can arrive there within 2 days, seen now or in the last 3 days, and their sums against yours without independents that stand still. Against it: orders in time, 0d is today. dismiss: the unit leaves you for good and can stand against you. Only a name with a point in it takes an order. Copy the whole name.";

    /// <summary>The relation of the seat to another player. The screen calls the last one unknown.</summary>
    public static string RelationName(DiplomaticRelation relation) => relation switch
    {
        DiplomaticRelation.Peace => "peace",
        DiplomaticRelation.War => "war",
        DiplomaticRelation.Alliance => "alliance",
        DiplomaticRelation.Unknown => "no relation yet",
        _ => throw new ArgumentOutOfRangeException(nameof(relation)),
    };

    /// <summary>The name of an overture in a handle.</summary>
    internal static string OvertureWord(SeatOverture overture) => overture switch
    {
        SeatOverture.Peace => "peace",
        SeatOverture.Alliance => "alliance",
        SeatOverture.Gift => "give",
        SeatOverture.War => "war",
        SeatOverture.Break => "break",
        _ => throw new ArgumentOutOfRangeException(nameof(overture)),
    };

    /// <summary>What an overture does, for the view.</summary>
    internal static string OvertureNote(SeatOverture overture) => overture switch
    {
        SeatOverture.Peace => "offers peace",
        SeatOverture.Alliance => "offers an alliance",
        SeatOverture.Gift => "gives that and asks for nothing",
        SeatOverture.War => "declares war",
        SeatOverture.Break => "ends the alliance, and peace stays",
        _ => throw new ArgumentOutOfRangeException(nameof(overture)),
    };

    /// <summary>What an overture does, for the panel and the receipts.</summary>
    internal static string OvertureDescription(SeatOverture overture) => overture switch
    {
        SeatOverture.Peace => "Offer peace to {0}",
        SeatOverture.Alliance => "Offer an alliance to {0}",
        SeatOverture.Gift => "Make a gift to {0}",
        SeatOverture.War => "Declare war on {0}",
        SeatOverture.Break => "End the alliance with {0}",
        _ => throw new ArgumentOutOfRangeException(nameof(overture)),
    };

    internal static string GiftText(int gold, int mana) => SeatView.Line($"{(gold == 0 ? "" : SeatView.Line($" with {gold} gold"))}{(mana == 0 ? "" : SeatView.Line($" with {mana} mana"))}");

    /// <summary>One offer of the last days between the seat and another player.</summary>
    internal static string ProposalLine(SeatProposal proposal)
    {
        string what = proposal.Kind switch
        {
            OfferPeace.Kind => "peace",
            ProposeAlliance.Kind => "an alliance",
            _ => "a gift",
        };
        string answer = proposal.Answer switch
        {
            DiplomaticActionReaction.Accept => "accepted",
            DiplomaticActionReaction.Reject => "refused",
            DiplomaticActionReaction.Ignore => "no answer",
            DiplomaticActionReaction.None => "no answer yet",
            _ => throw new InvalidOperationException($"{proposal.Answer} is no answer."),
        };
        return SeatView.Line($"Day {proposal.Day} {(proposal.IsOwn ? "you" : "they")} offered {what}{GiftText(proposal.Gold, mana: proposal.Mana)}: {answer}");
    }

    /// <summary>The words of the screen for what harms units on a field.</summary>
    public static string HazardName(FieldHazards hazard) => hazard switch
    {
        FieldHazards.Poison => "Poison Cloud",
        FieldHazards.Fire => "Fire",
        FieldHazards.HolyGround => "Holy Ground",
        FieldHazards.UnholyGround => "Unholy Ground",
        FieldHazards.PoisonPlant => "Poison Plant",
        FieldHazards.None or _ => throw new ArgumentOutOfRangeException(nameof(hazard)),
    };

    /// <summary>The word of the panel for the state of an order.</summary>
    public static string StateName(SeatOrderState state) => state switch
    {
        SeatOrderState.Accepted => "planned",
        SeatOrderState.Running => "runs now",
        SeatOrderState.Done => "done",
        SeatOrderState.Refused => "refused",
        SeatOrderState.Stopped => "stopped",
        SeatOrderState.Cancelled => "cancelled",
        _ => throw new ArgumentOutOfRangeException(nameof(state)),
    };

    /// <summary>
    /// A line in the characters that the fonts of the game draw. A model writes any character: the common signs become
    /// their plain forms, and another character outside code page 1252 becomes a question mark.
    /// </summary>
    public static string Readable(string line) => string.Concat(line.Select(Readable));

    // The font itself knows the plain form of the curly quotes, the two dashes and the ellipsis of the code page.
    private static string Readable(char character) => character switch
    {
        '\t' or '\n' or '\r' or '\u00a0' or (>= '\u2000' and <= '\u200a') or '\u202f' or '\u205f' or '\u3000' => " ",
        (>= '\u200b' and <= '\u200d') or '\u2060' or '\ufe0f' or '\ufeff' => "",
        '\u2010' or '\u2011' or '\u2012' or '\u2015' or '\u2212' => "-",
        '\u201a' => ",",
        '\u201b' or '\u2032' => "'",
        '\u201e' or '\u201f' or '\u2033' => "\"",
        '\u2039' => "<",
        '\u203a' => ">",
        '\u2190' => "<-",
        '\u2192' => "->",
        '\u2194' => "<->",
        '\u21d2' => "=>",
        '\u2264' => "<=",
        '\u2265' => ">=",
        // The second half of a character of two units. The first half already is a question mark.
        >= '\udc00' and <= '\udfff' => "",
        >= ' ' when Cp1252.IsMapped(character) => $"{character}",
        _ => "?",
    };

    /// <summary>The word for the end of a match.</summary>
    public static string OutcomeOf(SeatOutcome outcome) => outcome switch
    {
        SeatOutcome.Open => "open",
        SeatOutcome.Victory => "victory",
        SeatOutcome.Defeat => "defeat",
        SeatOutcome.Surrender => "surrender",
        SeatOutcome.Limit => "limit",
        _ => throw new InvalidOperationException($"{outcome} is no outcome."),
    };
}
