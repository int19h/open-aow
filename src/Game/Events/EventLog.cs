// Translated from EventLog.pas.
using Aow.Engine;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;
using Aow.Game.Audio;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Graphics;

namespace Aow.Game.Events;

// { ot=1 }
// day, unique ID, player
public partial class EventLog : EngineObject, IOwned<EventLogList>, IOwnedSink<EventLogList>
{
    public EventLog(CustomNode? owner, EngineObject holder) : base(null)
    {
        Holder = holder;
        // The log reads the map of the engine it reaches through its owner or its holder, before it
        // joins the owner, as the original read the global map before it set the owner. With no map
        // the day stays 0 and the player is Independent. The original leaves player index 0 there,
        // and Independent is the port's own choice, kept from the earlier property initializers.
        StrategicMap? strategicMap = (owner?.FindEngine() ?? FindEngine())?.StrategicMapOrNull;
        Day = strategicMap is not null ? strategicMap.Day : 0;
        Player = strategicMap is not null ? strategicMap.CurrentPlayer : PlayerId.Independent;
        SetOwner(owner);
    }

    // The list that holds the log. AcceptsOwner admits only that list, so the read never fails.
    public new EventLogList Owner => GetOwner<EventLogList>();

    protected sealed override bool AcceptsOwner(CustomNode owner) => owner is EventLogList;

    void IOwnedSink<EventLogList>.SetOwner(EventLogList owner) => SetOwner(owner);

    public int Day { get; set; }
    public int Id { get; set; }

    public PlayerId? Player { get; set; }

    /// <summary>
    /// True for a log whose window opens over a running battle. The other logs wait for its end
    /// (docs/specs/deviations.md section 164).
    /// </summary>
    public bool ShowsDuringBattle { get; set; }

    /// <summary>
    /// Whether the window opens again after the battle that closed it. A log that answers no counts as
    /// closed by the player, and its done callback runs at the start of the battle.
    /// </summary>
    public virtual bool ReopensAfterBattle => true;

    // EventLog.pas:358
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        Day = persister.Int32("Day", value: Day);
        Player = persister.OptionalPlayer(name: "Player", value: Player, width: IdWidth.UnsignedByte, fallback: 0);
        Id = persister.Int32("Id", value: Id);
    }

    /// <summary>The text of a kind that has none of its own.</summary>
    internal const string UnnamedText = "Default TEventLog";

    // EventLog.pas:371
    public virtual string GetText() => UnnamedText;

    // EventLog.pas:376
    public virtual Color TextColor
    {
        get
        {
            bool isPlayerValid = PlayerIdExtensions.ToOriginal(Player) > 0;
            if (isPlayerValid)
            {
                int count = Engine.StrategicMap.Players.Count;
                isPlayerValid = PlayerIdExtensions.ToOriginal(Player) < count;
            }

            int index = isPlayerValid ? Engine.StrategicMap.Players[Player].RequiredRace : RaceNumber.Independents;

            return AbilityRules.RaceColors[index];
        }
    }

    // EventLog.pas:386
    public virtual int? LeftIcon
    {
        get
        {
            bool isPlayerValid = PlayerIdExtensions.ToOriginal(Player) > 0;
            if (isPlayerValid)
            {
                int count = Engine.StrategicMap.Players.Count;
                isPlayerValid = PlayerIdExtensions.ToOriginal(Player) < count;
            }

            return isPlayerValid ? Engine.StrategicMap.Players[Player].PlayerRace : RaceNumber.Independents;
        }
    }

    // EventLog.pas:393. An entry with no middle icon has none.
    public virtual int? MiddleIcon => null;

    // EventLog.pas:398. An entry with no right icon has none.
    public virtual int? RightIcon => null;

    // EventLog.pas:366
    public virtual bool Visible => true;

    // EventLog.pas:425
    public virtual MapCoordinate GetLocation() => MapCoordinate.None;

    // EventLog.pas:444
    public virtual void PlayLoggedSfx(EventLogbook logbook) => AudioPlayback.PlaySample("SFX\\EVENTS\\NEWEVENT.WAV");

    // EventLog.pas:449
    public virtual void NotifyLogged(EventLogbook logbook)
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        if (strategicMap.SeatedPlayer == logbook.Player && strategicMap.Players[strategicMap.SeatedPlayer].GameOverStatus == GameOverStatus.None)
        {
            PlayLoggedSfx(logbook);
        }
    }

    // EventLog.pas:403
    public virtual bool Execute(bool isImmediate, ExecuteTrigger trigger, ExecuteDoneEvent? done)
    {
        if (trigger == ExecuteTrigger.User || ((trigger == ExecuteTrigger.Event || (trigger == ExecuteTrigger.NewTurn && Engine.StrategicMap.RequestCombatType)) && Engine.StrategicMap.SeatedPlayer == Player))
        {
            Engine.StrategicMap.TriggerExecuteEventLog(this, isImmediate: isImmediate, done);
            return true;
        }
        else
        {
            if (trigger == ExecuteTrigger.Event)
            {
                _ = AudioPlayback.PlaySample("SFX\\EVENTS\\NEWEVENT.WAV");
            }

            return false;
        }
    }

    /// <summary>
    /// Whether a log that waited for the end of a battle still opens. <paramref name="seat"/> is the
    /// player it joined the queue for. The logbook of another player replays the log at the start of that
    /// player's next turn. <paramref name="hasFallen"/> is true when the game ended for this player while the
    /// log waited. The next window is then the one that says so.
    /// </summary>
    public virtual bool IsDueAfterBattle(PlayerId? seat, bool hasFallen) => !hasFallen && seat == Engine.StrategicMap.SeatedPlayer;

    // EventLog.pas:432
    public virtual void ViewLocation()
    {
        MapCoordinate location = GetLocation();
        int x = location.X;
        int y = location.Y;
        int mapLevel = location.MapLevel;
        if (location.IsPlaced)
        {
            Engine.StrategicMap.CenterViewTo(x, y, mapLevel);
            Engine.StrategicMap.PlayCenterAnimation(x, y, mapLevel: mapLevel);
        }
    }

    // EventLog.pas:419
    public void CenterViewTo(int x, int y, int mapLevel)
    {
        Engine.StrategicMap.CenterViewTo(x, y, mapLevel);
        Engine.StrategicMap.PlayCenterAnimation(x, y, mapLevel: mapLevel);
    }

    internal static void DistributeEventLog(EventLog log, bool execute)
    {
        for (int playerNumber = 0, last = log.Engine.StrategicMap.Players.Count - 1; playerNumber <= last; playerNumber++)
        {
            Player? player = log.Engine.StrategicMap.Players[playerNumber];
            if (player.Status == PlayerStatus.Playing)
            {
                EventLog copyLog = log.Copy<EventLog>(log.Engine);
                player.EventLogbook.AddEvent(copyLog);
                if (playerNumber == PlayerIdExtensions.ToOriginal(log.Engine.StrategicMap.SeatedPlayer) && execute)
                {
                    _ = copyLog.Execute(false, trigger: ExecuteTrigger.Event, done: null);
                }
            }
        }
    }

    internal static void DistributeLocationEventLog(EventLog log, PlayerId? player, int x, int y, sbyte mapLevel, bool execute)
    {
        for (int playerNumber = 0, last = log.Engine.StrategicMap.Players.Count - 1; playerNumber <= last; playerNumber++)
        {
            StrategicMap strategicMap = log.Engine.StrategicMap;
            Player? targetPlayer = strategicMap.Players[playerNumber];
            if (targetPlayer.Status == PlayerStatus.Playing && (playerNumber == PlayerIdExtensions.ToOriginal(player) || !strategicMap.FoggedForPlayer(x, y, mapLevel: mapLevel, player: PlayerId.FromOriginal((sbyte)playerNumber))))
            {
                EventLog copyLog = log.Copy<EventLog>(log.Engine);
                targetPlayer.EventLogbook.AddEvent(copyLog);
                StrategicMap engineStrategicMap = log.Engine.StrategicMap;
                if (playerNumber == PlayerIdExtensions.ToOriginal(engineStrategicMap.SeatedPlayer) && engineStrategicMap.Players[playerNumber].PlayerType == PlayerType.Human && execute)
                {
                    _ = copyLog.Execute(false, trigger: ExecuteTrigger.Event, done: null);
                }
            }
        }
    }
}
