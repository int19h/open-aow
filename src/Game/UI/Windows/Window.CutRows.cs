using Aow.Game.UI.Controls;

namespace Aow.Game.UI.Windows;

// A window of which only the title bar is visible (issue 778).
public partial class Window
{
    /// <summary>
    /// The rows that the window lost at its lower edge while the controls keep the places that they have in the whole
    /// window. The window ends above these rows. What lies in them shows nothing and gets no press.
    /// </summary>
    public int CutRows { get; set; }

    protected internal override int ContentHeight => WinHeight + CutRows;

    private bool IsCut(UIComponent control) => CutRows > 0 && control.WinTop + control.WinHeight > WinHeight;
}
