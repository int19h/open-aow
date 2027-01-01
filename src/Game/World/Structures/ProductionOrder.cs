using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Rtl;
using Aow.Rtl.Host;
using static Aow.Rtl.DelphiTextCompare;

namespace Aow.Game.World.Structures;

public abstract record ProductionOrder
{
    // GetHashCode throws so a hash of this record cannot take an identity hash of its Type
    // through EqualityContract on the game thread (issue 417). Equals stays.
    public override int GetHashCode()
        => throw new NotSupportedException("ProductionOrder does not support identity hashing on the game thread (issue 417).");

    private static readonly Catalog<int, Func<int, int, int, ProductionOrder>> s_kinds = new("production order");

    // The production id, parameter and group id the original format stores.
    public abstract (int Kind, int Parameter, int GroupId) ToFields();

    // The order the three stored fields name. An id no kind registered reads as UnknownOrder,
    // which writes the three fields back unchanged.
    public static ProductionOrder FromFields(int kind, int parameter, int groupId)
        => s_kinds.TryGet(kind, out Func<int, int, int, ProductionOrder>? create) ? create(kind, parameter, groupId) : new UnknownOrder(kind, parameter, groupId);

    // Registers the kind of a production id. A second registration of an id throws.
    internal static void Register(int id, Func<int, int, int, ProductionOrder> create) => s_kinds.Add(id, create);

    // The production ids with a registered kind.
    internal static bool IsRegistered(int id) => s_kinds.TryGet(id, out _);

    // The city action the city screen and the city queries name this order by (City.pas:3220).
    public virtual CityAction CityAction => CityAction.None;

    // The unit production the screens draw for this order, or null.
    public virtual int? UnitProductionIndex => null;

    // The queue line (Structur.PAS:840).
    public virtual string Name(ProductionControl control) => AbilityRules.TranslateResourceString(control.Engine, text: GameTables.UnknownText);

    // The line of the running order (Structur.PAS:865).
    public virtual string NameProgressive(ProductionControl control) => AbilityRules.TranslateResourceString(control.Engine, text: GameTables.UnknownText);

    // Whether Control can start the order now, with the reason when it cannot (Structur.PAS:361).
    public virtual Verdict CanExecute(ProductionControl control) => new Verdict.Refused(WaitingNote(control));

    // Starts the order inside the control's update bracket (Structur.PAS:392).
    public virtual void Execute(ProductionControl control)
    {
    }

    // Starts the order once the control's update bracket closed (City.pas:434, PrdPlace.pas:238).
    public virtual void Executed(ProductionControl control)
    {
    }

    // The order's turns ran out in the turn of Player (Structur.PAS:804).
    public virtual void Complete(ProductionControl control, PlayerId player)
    {
    }

    // The order is still running with no turns left after Complete (City.pas:496, PrdPlace.pas:231).
    public virtual void Completed(ProductionControl control)
    {
    }

    // The running order is cancelled, before the control refunds it (City.pas:573).
    public virtual void Cancel(ProductionControl control)
    {
    }

    // Whether a looping queue puts the order back at its end (Structur.PAS:837, City.pas:604).
    public virtual bool Loopable(ProductionControl control) => true;

    // Whether the order in the queue bars further entries (Structur.PAS:834, City.pas:595).
    public virtual bool LocksQueue(ProductionControl control) => false;

    // The city screen's activity image (AoWCityScreen.pas:904).
    public virtual int ActivityImage(City city) => 40;

    // The production screen's activity image (AoWProdScreen.pas:719).
    public virtual int ActivityImage(ProductionPlace place) => 4;

    /// <summary>The answer of <see cref="CitySequence"/> for a part of the city that shows no image.</summary>
    public const int NoCityPicture = -1;

    // The image sequence of City's map image while the order runs, Row 0 to 2 from the top
    // (City.pas:2503, 2539, 2575): null for the race image, NoCityPicture for no image.
    public virtual int? CitySequence(City city, int row) => null;

    // The number of the picture in the activity column of the realm screen (AoWRealm.pas), or null for no picture.
    public virtual int? RealmActivity(City city) => null;

    // The info window's lines for the order at the head of Control's queue (AoWInfoWin.pas:439, 496).
    public virtual void ActivityLines(ProductionControl control, DelphiStringCollection lines) => lines.Text = NameProgressive(control);

    // The base control's waiting note, or null when the control does not wait. The original sets it
    // first and continues with the costs, so an order that can start keeps it and a missing cost replaces it.
    private static string? WaitingNote(ProductionControl control)
        => control.Status == ProductionControlStatus.Waiting
            ? $"({LowerCase(AbilityRules.TranslateResourceString(control.Engine, text: s_waitingText))})"
            : null;

    // The answer for an order that Control can pay.
    protected static Verdict AllowWithWaitingNote(ProductionControl control)
        => WaitingNote(control) is { } note ? new Verdict.AllowedWithNote(note) : Verdict.Allow;

    // Changes the relation of City's race to the control's player by Change.
    protected static void ChangeRelation(ProductionControl control, City city, int change) => ChangeRelation(control, city, player: control.GetPlayer(), change);

    // A cancel pays the relation back to the player who gave the order. The original pays the owner of the city,
    // who can be another player by then (deviations.md section 360).
    protected static void PayBackRelation(ProductionControl control, City city, int change)
        => ChangeRelation(control, city, player: GateSwitches.EmulateOriginalBugs ? control.GetPlayer() : control.Settings.Player, change);

    private static void ChangeRelation(ProductionControl control, City city, PlayerId? player, int change)
    {
        Race race = control.Engine.StrategicMap.Races.GetRace(city.Race);
        race.SetPlayerRelationValue(player, relationValue: race.GetPlayerRelationValue(player) + change);
    }

    // Adds Text at City to the logbook of the control's player.
    protected static void Log(ProductionControl control, City city, string text)
    {
        CityProductionEventLog log = new(null, holder: control);
        StrategicMap strategicMap = control.Engine.StrategicMap;
        log.Player = control.GetPlayer();
        log.Text = text;
        log.SetLocation(level: city.HexLevel, y: city.HexY, x: city.HexX);
        // The log reads the day and player of its creator engine, so it lands on that engine's map too.
        EventLogbook logbook = strategicMap.Players[log.Player].EventLogbook;
        logbook.AddEvent(log);
    }

    // Charges the settings' costs to the settings' player.
    protected static void Pay(ProductionControl control)
    {
        Player? player = control.Engine.StrategicMap.Players[control.Settings.Player];
        player.SetGems(player.Gems - control.Settings.Gold);
        player.MagicControl.SetMana(player.MagicControl.Mana - control.Settings.Mana);
    }

    private static readonly string s_waitingText = "Waiting";
}
