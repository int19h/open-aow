// Translated from NetworkE.pas.
using Aow.Engine.Nodes;
using Aow.Formats.Tree;

namespace Aow.Game.Net;

// FSender, FReceiver (player indices, stored with ids 1 and 2). The base of the
// packages that TPlayerCommunicator sends
public class DataPackage(CustomNode? owner) : EngineObject(owner)
{
    // NetworkE.pas:592
    // { The original does not call the inherited ReadWrite. }
    public override void PersistFields(IPersister persister)
    {
        Sender = persister.Int32("Sender", value: Sender);
        Receiver = persister.Int32("Receiver", value: Receiver);
    }

    // NetworkE.pas:598
    public override void MainPersist(IPersister persister) => PersistFields(persister);

    // NetworkE.pas:586
    public virtual string Name() => GetType().Name;

    public int Sender { get; set; }
    public int Receiver { get; set; }
}
