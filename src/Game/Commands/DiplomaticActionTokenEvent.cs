// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Formats.Tree;
using Aow.Game.Net;
using Aow.Game.Session;

namespace Aow.Game.Commands;

public enum DiplomaticOperation
{
    Send = 0,
    Accept = 1,
    Reject = 2,
}

// Operation, Action
public class DiplomaticActionTokenEvent(CustomNode? owner) : TokenEvent(owner)
{

    // Diplomacy.pas:1125
    public new const int ClassId = 135_432;

    public DiplomaticOperation Operation { get; set; }
    public DiplomaticAction? Action { get; set; }

    // Diplomacy.pas:1140
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        Action = persister.Created("Action", persistable: Action);
        Operation = (DiplomaticOperation)persister.Int32("Operation", value: (int)Operation);
    }

    // Diplomacy.pas:1147
    public override ExecuteResult Execute(TokenExecutor executor)
    {
        // The sender gives the event its action, or the load reads it.
        switch (Operation)
        {
            case DiplomaticOperation.Send:
                if (Action!.CanSend().IsAllowed)
                {
                    Action.ExecuteSend(this);
                    Action.UpdateAIDiplomaticActionsLog(Action.Source);
                }

                break;
            case DiplomaticOperation.Accept:
                if (Action!.CanAccept().IsAllowed)
                {
                    Action.ExecuteAccept(this);
                    Action.UpdateAIDiplomaticActionsLog(Action.Target);
                }

                break;
            case DiplomaticOperation.Reject:
                if (Action!.CanReject().IsAllowed)
                {
                    Action.ExecuteReject(this);
                    Action.UpdateAIDiplomaticActionsLog(Action.Target);
                }

                break;
            default:
                break;
        }

        return ExecuteResult.Done;
    }
}
