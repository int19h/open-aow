// Translated from AoWE.pas.
using System.Diagnostics.CodeAnalysis;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;

using Aow.Game.Audio;
using Aow.Game.Combat;

using Aow.Game.Magic.Abilities;

using Aow.Game.Session;

using Aow.Game.World.Map;
using Aow.Graphics;
using Aow.Rtl.Host;

namespace Aow.Game.Events;

// Logbook
public partial class CombatEventLog(CustomNode? owner, EngineObject holder) : EventLog(owner, holder: holder)
{

    // Combat2.pas:413
    public new const int ClassId = 131_810;

    // SetCombatLogbook files it when the log is created, and a stored log loads its own. Before
    // that it is null.
    [AllowNull]
    public CombatLogbook Logbook { get; private set; }

    // Combat2.pas:428
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        Logbook = persister.Created("Logbook", objectValue: Logbook);
    }

    // Combat2.pas:461
    public override string GetText() => Logbook.FinalData.Header;

    // Combat2.pas:431
    public override Color TextColor
    {
        get
        {
            CombatData data = Logbook.FinalData;
            if (data.Players.GetPlayers(data.AttackerPlayer).Player != PlayerId.Independent)
            {
                CombatPlayer attackingCombatPlayer = data.Players.GetPlayers(data.AttackerPlayer);
                Player? attackingPlayer = Engine.StrategicMap.Players[attackingCombatPlayer.Player];
                return AbilityRules.RaceColors[attackingPlayer.RequiredRace];
            }
            else
            {
                return AbilityRules.RaceColors[RaceNumber.Independents];
            }
        }
    }

    // Combat2.pas:440
    public override int? LeftIcon
    {
        get
        {
            CombatData data = Logbook.FinalData;
            if (data.Players.GetPlayers(data.AttackerPlayer).Player != PlayerId.Independent)
            {
                CombatPlayer attackingCombatPlayer = data.Players.GetPlayers(data.AttackerPlayer);
                return Engine.StrategicMap.Players[attackingCombatPlayer.Player].PlayerRace;
            }
            else
            {
                return RaceNumber.Independents;
            }
        }
    }

    // Combat2.pas:449
    public override int? MiddleIcon => 13;

    // Combat2.pas:452
    public override int? RightIcon
    {
        get
        {
            CombatData data = Logbook.FinalData;
            if (data.Players.GetPlayers(data.DefenderPlayer).Player != PlayerId.Independent)
            {
                CombatPlayer defendingCombatPlayer = data.Players.GetPlayers(data.DefenderPlayer);
                return Engine.StrategicMap.Players[defendingCombatPlayer.Player].PlayerRace;
            }
            else
            {
                return RaceNumber.Independents;
            }
        }
    }

    // Combat2.pas:467
    public override void PlayLoggedSfx(EventLogbook logbook) => _ = AudioPlayback.PlaySample(Logbook.InitialData.Players.IndexOfPlayer(Engine.StrategicMap.SeatedPlayer) is not null ? "SFX\\EVENTS\\ROLL.WAV" : "SFX\\EVENTS\\NEWEVENT.WAV");

    // Combat2.pas:474
    public override bool Execute(bool isImmediate, ExecuteTrigger trigger, ExecuteDoneEvent? done)
    {
        switch (trigger)
        {
            case ExecuteTrigger.User:
                Engine.StrategicMap.TriggerExecuteEventLog(this, isImmediate: false, done);
                return true;
            case ExecuteTrigger.Event:
            case ExecuteTrigger.NewTurn:
                bool showCombat;
                if (Logbook.InitialData.Players.IndexOfPlayer(Engine.StrategicMap.SeatedPlayer) is not null)
                {
                    CombatData data = Logbook.InitialData;
                    StrategicMap strategicMap = Engine.StrategicMap;
                    showCombat = data.Players.GetPlayers(data.AttackerPlayer).Player == strategicMap.SeatedPlayer;
                    showCombat = showCombat || (strategicMap.RequestCombatType && strategicMap.ConnectionType == PlayerConnectionType.Email && Logbook.InitialData.Players.GetPlayers(Logbook.InitialData.DefenderPlayer).Player == strategicMap.SeatedPlayer);
                    showCombat = showCombat || (trigger == ExecuteTrigger.Event && strategicMap.PlayMode == PlayMode.Turn && Engine.Registry.ReadClassicWindowPopupEvents().Contains(WindowPopupEvents.Combat));
                    showCombat = showCombat || (trigger == ExecuteTrigger.Event && strategicMap.PlayMode == PlayMode.Simultaneous && Engine.Registry.ReadSimultaneousWindowPopupEvents().Contains(WindowPopupEvents.Combat));
                    // The original reads a result of the logbook that nothing sets, so it never refuses (deviations.md section 223).
                    showCombat = showCombat && (GateSwitches.EmulateOriginalBugs || Logbook.FinalData.CombatResult != (int)CombatResult.NoDefenders);
                }
                else
                {
                    showCombat = false;
                }

                showCombat = showCombat || Logbook.PlayerEliminated;
                if (showCombat)
                {
                    Engine.StrategicMap.TriggerExecuteEventLog(this, isImmediate: false, done);
                    return true;
                }
                else
                {
                    return false;
                }
            default:
                break;
        }

        return false;
    }

    // Combat2.pas:416
    // The battle holds its logbook, and the logbook outlives the battle in the log of the player. From here on the
    // logbook reaches the engine without the battle, so the battle leaves the memory with its units and its map.
    public void SetCombatLogbook(CombatLogbook? logbook)
    {
        Logbook = logbook;
        if (logbook is not null && FindEngine() is { } engine)
        {
            logbook.Holder = engine;
        }
    }

    public override void ViewLocation()
    {
        CombatData data = Logbook.FinalData;
        CenterViewTo(data.Location.X, data.Location.Y, mapLevel: data.Location.MapLevel);
    }
}
