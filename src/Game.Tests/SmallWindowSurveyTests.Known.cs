namespace Aow.Game.Tests;

public sealed partial class SmallWindowSurveyTests
{
    // One line for each control: the module, the window, the panels, the control, the fault, and the sizes that have
    // it. No line is ever added. A later item of issue 778 removes the lines of the windows that it repairs.
    private const string KnownFaults = """
        FileDialogWindow/FileDialog/SavePnl/SavedInfo covered: 720x360
        """;
}
