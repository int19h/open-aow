namespace Aow.Game;

// Port settings that the original does not have (issue 792).
public sealed partial class GameSettings
{
    private const string ClosedPanelsKey = "OpenAoW\\Closed Panels";

    /// <summary>
    /// True when each saved place of a side panel is a choice of the player. An older version, and the original, saved
    /// the first layout of their image for the other panels.
    /// </summary>
    internal bool ReadPanelPlacesAreChosen()
    {
        bool areChosen = false;
        Boolean("OpenAoW", name: "Panel Places Are Chosen", value: ref areChosen, mode: ReadWriteMode.Read);
        return areChosen;
    }

    internal void WritePanelPlacesAreChosen()
    {
        bool areChosen = true;
        Boolean("OpenAoW", name: "Panel Places Are Chosen", value: ref areChosen, mode: ReadWriteMode.Write);
    }

    internal bool ReadPanelClosed(string panelName)
    {
        bool isClosed = false;
        Boolean(ClosedPanelsKey, name: panelName, value: ref isClosed, mode: ReadWriteMode.Read);
        return isClosed;
    }

    internal void WritePanelClosed(string panelName, bool isClosed)
        => Boolean(ClosedPanelsKey, name: panelName, value: ref isClosed, mode: ReadWriteMode.Write);
}
