// Translated from AoWE.pas.
using Aow.Engine.Nodes;

using Aow.Formats;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Rtl;
using Aow.Rtl.Host;

using static Aow.Rtl.DelphiStrings;

namespace Aow.Game.Events;

// { Interface declaration run owned by P1. }
// reason, disconnected player
public class PlayerConnectionEventLog(CustomNode? owner, EngineObject holder) : MessageEventLog(owner, holder)
{
    private PlayerConnectionReason _reason;
    private PlayerId? _disconnectedPlayer = PlayerId.Independent;

    // PlayerC.PAS:1714
    public override bool Yes()
    {
        SaveGameEventLog log = new(null, holder: CreationHolder())
        {
            ShowsDuringBattle = true,
            DefaultName = "",
            Directory = $"{Engine.StartupDirectory}Save\\",
        };
        Engine.StrategicMap.TriggerTypedExecuteEventLog(log, isImmediate: false, done: ExitSaveGameCallback);
        return true;
    }

    // PlayerC.PAS:1726
    public override bool No()
    {
        Engine.StrategicMap.ExecuteExitGame();
        return true;
    }

    // PlayerC.PAS:1671
    public void Setup(PlayerId? player, PlayerConnectionReason reason)
    {
        // The game ends, so the question does not wait for the end of a battle.
        ShowsDuringBattle = true;
        _reason = reason;
        _disconnectedPlayer = player;
        switch (_reason)
        {
            case PlayerConnectionReason.OutOfSync:
                Buttons = MessageEventLogButtons.YesNo;
                string outOfSync = AbilityRules.TranslateResourceString(Engine, text: s_outOfSyncText);
                Message.Text = outOfSync;
                string translatedText = AbilityRules.TranslateResourceString(Engine, text: s_terminateGameSaveText);
                _ = Message.Add(translatedText);
                break;
            case PlayerConnectionReason.TimedOut:
                Buttons = MessageEventLogButtons.YesNo;
                string name = Engine.StrategicMap.Players[_disconnectedPlayer].GetName();
                string timeOutMessage = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: s_connectionTimeOutFormat), arguments: [name]);
                Message.Text = timeOutMessage;
                _ = Message.Add("");
                string terminateGameSave = AbilityRules.TranslateResourceString(Engine, text: s_terminateGameSaveText);
                _ = Message.Add(terminateGameSave);
                break;
            case PlayerConnectionReason.Lost:
                Buttons = MessageEventLogButtons.YesNo;
                if (_disconnectedPlayer is not null)
                {
                    string disconnectedPlayerName = Engine.StrategicMap.Players[_disconnectedPlayer].GetName();
                    string connectionLostMessage = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: s_connectionLostFormat), arguments: [disconnectedPlayerName]);
                    Message.Text = connectionLostMessage;
                }
                else
                {
                    string connectionLost = AbilityRules.TranslateResourceString(Engine, text: s_connectionLostText);
                    Message.Text = connectionLost;
                }

                _ = Message.Add("");
                string terminateGameSaveText = AbilityRules.TranslateResourceString(Engine, text: s_terminateGameSaveText);
                _ = Message.Add(terminateGameSaveText);
                break;
            default:
                break;
        }
    }

    // PlayerC.PAS:1703
    public void ExitSaveGameCallback(SaveGameEventLog log)
    {
        if (!IsEmpty(log.FileName))
        {
            try
            {
                if (Engine.Campaign is not null)
                {
                    Engine.SaveCampaign(log.FileName);
                }
                else
                {
                    Engine.SaveHsm(log.FileName, progress: null, profile: GameProfile.WorldMap);
                }
            }
            catch (Exception error)
            {
                HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
                string message = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: GameText.CouldNotSaveFormat), arguments: [PlayerFiles.HostName(log.FileName)]);
                Engine.StrategicMap.ShowWarning(message);
                return;
            }
        }

        // Cancel reaches this exit once. The original calls it twice (deviations.md section 104).
        Engine.StrategicMap.ExecuteExitGame();
    }

    public enum PlayerConnectionReason
    {
        TimedOut = 1,
        Lost = 2,
        OutOfSync = 3
    }

    private static readonly string s_connectionLostText = "Connection Lost!";
    private static readonly string s_connectionLostFormat = "Connection to %s lost!";
    private static readonly string s_connectionTimeOutFormat = "Connection to %s timed out!";
    private static readonly string s_outOfSyncText = "Out of sync!";
    private static readonly string s_terminateGameSaveText = "The game will be terminated, do you want to save?";

}
