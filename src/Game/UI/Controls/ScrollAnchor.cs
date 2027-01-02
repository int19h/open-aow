using Aow.Rtl.Host;

namespace Aow.Game.UI.Controls;

/// <summary>
/// The rows of a list or of a text that the player looks at while the image gets another size (issue 824). A control
/// that showed its end shows the end again, and every other one keeps the place of its first row. A row of sizes starts
/// from the place that the player chose last.
/// </summary>
internal sealed class ScrollAnchor
{
    // The size of the image at the last draw. Every layout up to the next draw belongs to the change.
    private (int Width, int Height)? _drawnImage;
    private (Kept Kept, Rows Made)? _last;

    /// <summary>The player sees the control now as it is laid out.</summary>
    public void NoteDrawn(Control control) => _drawnImage = ImageOf(control);

    /// <summary>The place to show, or null when the image has the size of the last draw.</summary>
    /// <param name="control">The control that gets its layout.</param>
    /// <param name="present">The rows from before this layout.</param>
    /// <param name="isAtEnd">Tells whether these rows are the end.</param>
    /// <param name="firstPlace">The place of the first of these rows.</param>
    public Kept? Find(Control control, Rows present, bool isAtEnd, ScrollPlace firstPlace)
    {
        if (GateSwitches.EmulateOriginalBugs || _drawnImage is not { } drawnImage || ImageOf(control) is not { } image || image == drawnImage)
        {
            return null;
        }

        if (_last is not { } last || last.Made != present)
        {
            _last = last = (new Kept(firstPlace, isAtEnd), present);
        }

        return last.Kept;
    }

    /// <summary>The rows that the layout made of the place.</summary>
    public void NoteMade(Kept kept, Rows made) => _last = (kept, made);

    private static (int Width, int Height)? ImageOf(Control control)
        => control.WindowOrNull?.WindowManagerOrNull is { } manager ? (manager.WinWidth, manager.WinHeight) : null;

    internal readonly record struct Kept(ScrollPlace First, bool IsAtEnd);
}

/// <summary>A row of a list, or the character of a text where a row begins. A text that wraps again keeps the character.</summary>
internal readonly record struct ScrollPlace(int Item, int Character = 0) : IComparable<ScrollPlace>
{
    public int CompareTo(ScrollPlace other) => (Item, Character).CompareTo((other.Item, other.Character));
}

/// <summary>The rows that a control shows, and how many it has.</summary>
internal readonly record struct Rows(int First, int VisibleCount, int Count);
