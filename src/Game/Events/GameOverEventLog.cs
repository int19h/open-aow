// Translated from EventLog.pas.
using Aow.Engine;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;

using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.Events;

// message, inherited player
public partial class GameOverEventLog(CustomNode? owner, EngineObject holder) : EventLog(owner, holder: holder)
{
    // EventLog.pas:777
    public new const int ClassId = 131_812;

    public DelphiStringList Message { get; } = [];
    public PlayerId? TargetPlayer { get; set; } = PlayerId.Independent;

    // EventLog.pas:780
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        persister.Lines(name: "Message", lines: Message);
    }

    // EventLog.pas:783
    public override string GetText()
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        switch (strategicMap.Players.GetPlayers(Player).GameOverStatus)
        {
            case GameOverStatus.Lost:
                string loserName = strategicMap.Players.GetPlayers(Player).GetName();
                return DelphiFormat.Format(AbilityRules.TranslateResourceString(Engine, text: s_gameOverDefeatEventLogFormat), args: [loserName]);
            case GameOverStatus.Won:
                string winnerName = Engine.StrategicMap.Players.GetPlayers(Player).GetName();
                return DelphiFormat.Format(AbilityRules.TranslateResourceString(Engine, text: s_gameOverVictoryEventLogFormat), args: [winnerName]);
            case GameOverStatus.None:
            default:
                break;
        }

        return "";
    }

    // EventLog.pas:794
    public override bool Execute(bool isImmediate, ExecuteTrigger trigger, ExecuteDoneEvent? done)
    {
        switch (trigger)
        {
            case ExecuteTrigger.User:
                if (Engine.StrategicMap.SeatedPlayer != Player)
                {
                    Engine.StrategicMap.TriggerExecuteEventLog(this, isImmediate: isImmediate, done);
                    return true;
                }
                else
                {
                    return false;
                }
            case ExecuteTrigger.Event:
                Engine.StrategicMap.TriggerExecuteEventLog(this, isImmediate: isImmediate, done);
                return true;
            case ExecuteTrigger.NewTurn:
                Engine.StrategicMap.TriggerExecuteEventLog(this, isImmediate: isImmediate, done);
                return true;
            default:
                return false;
        }
    }

    // The window ends the player's part in the game (Handled), whoever is seated.
    public override bool IsDueAfterBattle(PlayerId? seat, bool hasFallen) => true;

    // EventLog.pas:791
    public void Handled() => Engine.StrategicMap.GameOverEventHandled(Player);

    private static readonly string s_gameOverDefeatEventLogFormat = "%s is defeated!";
    private static readonly string s_gameOverVictoryEventLogFormat = "%s is victorious!";
}
