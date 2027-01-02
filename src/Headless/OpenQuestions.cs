using Aow.Game;
using Aow.Game.Combat;
using Aow.Game.Events;

namespace Aow.Headless;

/// <summary>
/// Answers the windows of a human seat that hold up a move, in a run without a player. The host closes each window at
/// once, and a window that closes without a choice ends the move behind it. An attack of a computer player on a human
/// seat then never became a battle.
/// </summary>
internal static class OpenQuestions
{
    public static void Answer(EventLog log)
    {
        switch (log)
        {
            // The window of the game opens with a kind of battle chosen. Only a human attacker has a button for no battle.
            case CombatTypeRequestEventLog { CombatType: CombatType.None } battle:
                battle.Select(CombatType.Fast);
                break;
            // A computer player takes each offer that it has the gold for (ArmyNegotiateMoveTokenEvent.NegotiateArmy).
            case NegotiateRequestEventLog offer:
                _ = offer.Accept() is Verdict.Refused ? offer.Reject() : Verdict.Allow;
                break;
            default:
                break;
        }
    }
}
