// Translated from NetworkE.pas.
using Aow.Engine.Nodes;
using Aow.Formats.Tree;
using Aow.Game.Net;

namespace Aow.Game.Commands;

// FTokenCounter (stored with id 10. -1 until the executer numbers the event). The
// base of the game's token events
public class TokenEvent(CustomNode? owner) : EngineObject(owner), IOwned<TokenEventReferenceList>, IOwnedSink<TokenEventReferenceList>
{
    // A reference list holds the token event and owns it only while the list saves or loads it, and
    // nothing else owns it. AcceptsOwner admits only that list, so the read never fails.
    public new TokenEventReferenceList Owner => GetOwner<TokenEventReferenceList>();

    protected sealed override bool AcceptsOwner(CustomNode owner) => owner is TokenEventReferenceList;

    void IOwnedSink<TokenEventReferenceList>.SetOwner(TokenEventReferenceList owner) => SetOwner(owner);

    // NetworkE.pas:950
    public new const int ClassId = ClassIdTokenEvent;

    // NetworkE.pas:969
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        TokenCounter = persister.Int32("TokenCounter", value: TokenCounter);
    }

    // The executor ends an event after its last run, or unrun when the game ends. An event gets a sound, a
    // picture or a hold on a troop only from its first run, so a list that holds events ends none.
    // NetworkE.pas:975
    public virtual ExecuteResult Execute(TokenExecutor executor) => ExecuteResult.Done;

    public virtual bool Validate() => true;

    /// <summary>
    /// Whether the event ends a player's turn when it executes. The invariant checker runs every
    /// rule after such an event and the cheap rules after any other (issue 404).
    /// </summary>
    internal virtual bool EndsTurn => false;

    public int TokenCounter { get; set; } = -1;

    public bool IsDisposed { get; private set; }

    public override void Dispose()
    {
        IsDisposed = true;
        base.Dispose();
    }

    private const short ClassIdTokenEvent = 1_361;

}
