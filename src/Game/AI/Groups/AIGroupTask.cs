// Translated from AoWE.pas.
using System.Diagnostics.CodeAnalysis;
using Aow.Engine.Nodes;
using Aow.Rtl;

namespace Aow.Game.AI.Groups;

// cycles, control, status, state
public class AIGroupTask(CustomNode? owner) : EngineObject(owner)
{
    [SuppressMessage("Style", "IDE0052:Remove unread private members", Justification = "Construction snapshots record this field, and the Delphi field is only written.")]
    private int _processCycles;

    // Activate sets it.
    public AIGroupControl GroupControl { get; protected set; } = null!;
    public AIGroupTaskStatuses Status { get; private set; }
    public bool IsDone { get; private set; } = true;

    protected void ClearDone() => IsDone = false;

    protected void MarkDone() => IsDone = true;

    // The machine returns to its first step. A start after done clears the mark.
    protected internal virtual void Restart() => ClearDone();

    protected internal virtual string StepName => IsDone ? "Done" : "Start";

    public bool IsDisposed { get; private set; }

    // A task ends when its control starts another one, or with the control or task that keeps it in a field. Each task
    // gives the units and groups that it still holds back.
    public override void Dispose()
    {
        IsDisposed = true;
        base.Dispose();
    }

    // AIGroup.pas:1374
    public virtual void Validate()
    {
    }

    // AIGroup.pas:1383
    public virtual bool Busy => Status.Contains(AIGroupTaskStatuses.Activated) && !IsDone;

    // AIGroup.pas:1388
    public virtual bool Activate(AIGroupControl control)
    {
        _processCycles = 0;
        GroupControl = control;
        Status |= AIGroupTaskStatuses.Activated;
        Restart();
        return true;
    }

    // AIGroup.pas:1397
    public virtual void Deactivate() => Status &= ~AIGroupTaskStatuses.Activated;

    // AIGroup.pas:1402
    public virtual bool Process()
    {
        Done();
        return false;
    }

    // AIGroup.pas:1378
    public void Done() => MarkDone();

    // AIGroup.pas:1408
    public bool MainProcess()
    {
        try
        {
            _processCycles += 1;
            Validate();
            bool busy = false;
            int cycleCount = 0;
            while (!busy && !IsDone && (cycleCount == 0 || GetEngine().StrategicMap.AIExecutor.ProcessTimeLeft > 0))
            {
                cycleCount += 1;
                busy = Process();
            }
        }
        catch (Exception error)
        {
            string text = $"{GetType().Name} exception during state ({StepName})";
            HostLog.CaughtFailure(RtlHost.Logger, error: error, text: text);
            throw new InvalidOperationException(text);
        }

        return !IsDone;
    }
}
