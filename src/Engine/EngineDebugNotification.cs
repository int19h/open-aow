
namespace Aow.Engine;

public sealed class EngineDebugNotification
{
    // { TEngine.OutputDebugStr / OutputDebugMessage hand this to the debug events }
    public struct DebugInfo
    {
        public DebugChannel Channel { get; set; }

        public string Text { readonly get => field ?? ""; set; }
    }
}
