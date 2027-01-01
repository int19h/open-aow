using Aow.Rtl.Localize;

namespace Aow.Rtl.Host;

/// <summary>The messages of <see cref="InputFault"/>. Each one is a whole text, so a translation can change its order.</summary>
[PortTexts]
internal static class InputFaultText
{
    internal const string ContinuedWithSave = "The game hit an error and continued. A postmortem save was written to %0:s.";
    internal const string ContinuedWithoutSave = "The game hit an error and continued. The postmortem save failed.";

    // Shown once after a frame that left a draw out (deviations.md section 130). A host whose player
    // can open the folders names the open log path. The other hosts use DrawLeftOut.
    internal const string DrawLeftOutWithLog = "The game hit an error while drawing and left that part out. The detail is in %0:s.";
    internal const string DrawLeftOut = "The game hit an error while drawing and left that part out.";
}
