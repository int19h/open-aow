// Translated from NetworkE.pas.
using System.Diagnostics.CodeAnalysis;
using Aow.Engine;
using Aow.Engine.Nodes;
using Aow.Game.Session;
using Aow.Rtl;

namespace Aow.Game.Net;

// _engine, Received, _receivedPackage, SendStream, ReceiveStream, _playerCommunicationControl, Processed
public sealed class PlayerCommunicator(CustomNode? owner, GameEngine engine) : EngineObject(owner)
{
    private readonly GameEngine _engine = engine;

    internal event EventHandler? Received;

    internal MemoryStream SendStream { get; } = new MemoryStream();
    internal MemoryStream ReceiveStream { get; } = new MemoryStream();

    internal event EventHandler? Processed;

    // NetworkE.pas:629
    public bool ActivatePlayerCommunicationControl(PlayerCommunicationControl playerCommunicationControl)
    {
        PlayerCommunicationControl = playerCommunicationControl;
        if (PlayerCommunicationControlOrNull is null || PlayerCommunicationControl.Activate(this))
        {
            return true;
        }

        PlayerCommunicationControl = null;
        return false;
    }

    // NetworkE.pas:651
    public void Process()
    {
        while (ReceiveDataPackage())
        {
        }

        EventHandler? handlers = Processed;
        EventChecks.AtMostOneHandler(handlers, owner: this, eventName: nameof(Processed));
        handlers?.Invoke(this, e: EventArgs.Empty);
    }

    // NetworkE.pas:615
    public override void Dispose()
    {
        Received = null;
        SendStream.Dispose();
        ReceiveStream.Dispose();
        Processed = null;
        PlayerCommunicationControl = null;

        base.Dispose();
    }

    // NetworkE.pas:658
    public bool ReceiveDataPackage()
    {
        ReceiveStream.Clear();
        ReceiveStream.Position = 0;
        if (PlayerCommunicationControl.ReceivePackageData(ReceiveStream))
        {
            try
            {
                EngineObject? engineObject = Engine.RetrieveEngineObject(ReceiveStream, progress: null);
                if (engineObject is DataPackage received)
                {
                    ReceivedPackage = received;
                    EventHandler? handlers = Received;
                    EventChecks.AtMostOneHandler(handlers, owner: this, eventName: nameof(Received));
                    handlers?.Invoke(this, e: EventArgs.Empty);
                }
                else
                {
                    engineObject?.Dispose();
                }
            }
            catch (Exception error)
            {
                HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
            }

            ReceivedPackage = null;
            return true;
        }
        else
        {
            return false;
        }
    }

    // NetworkE.pas:685
    public bool SendDataPackage(DataPackage package, PlayerId? sender, int receiver)
    {
        package.Sender = PlayerIdExtensions.ToOriginal(sender);
        package.Receiver = receiver;
        SendStream.Clear();
        if (!Engine.StoreEngineObject(SendStream, engineObject: package, progress: null))
        {
            Engine.StrategicMap.PlayerConnectionLost();
            return false;
        }
        SendStream.Position = 0;
        return PlayerCommunicationControl.SendPackageData(receiver, stream: SendStream);
    }

    public override GameEngine Engine => _engine;

    public DataPackage? ReceivedPackage { get; private set; }
    // The setup of a map activates a control before the game reads it. Before that step and after the map
    // is disposed it is null, and a reader that asks for that state reads the nullable twin.
    [AllowNull]
    public PlayerCommunicationControl PlayerCommunicationControl { get; private set; }
    public PlayerCommunicationControl? PlayerCommunicationControlOrNull => PlayerCommunicationControl;
}
