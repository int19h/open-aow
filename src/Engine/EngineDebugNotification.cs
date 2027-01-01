
namespace Aow.Engine;

public sealed class EngineDebugNotification
{
    // { TEngine.OutputDebugStr / OutputDebugMessage hand this to the debug events }
    public readonly record struct DebugInfo
    {
        public DebugChannel Channel { get; init; }

        public string Text { get => field ?? ""; init; }
    }
}
