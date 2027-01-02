namespace Aow.Game.Host;

/// <summary>What a finger moves when it starts to move at a point of the image.</summary>
public enum FingerDragTarget
{
    /// <summary>The finger is a mouse with its left button down.</summary>
    Mouse,

    /// <summary>The map follows the finger.</summary>
    Map,

    /// <summary>A list or a text follows the finger, in wheel steps.</summary>
    List,
}

/// <summary>The target of a finger or a wheel.</summary>
/// <param name="Target">What moves.</param>
/// <param name="StepHeight">For a list the height in pixels of one wheel step.</param>
/// <param name="TurnsPages">A movement to the side turns a page of the book there (<see cref="IDisplayEvents.TurnPage"/>).</param>
public readonly record struct FingerDrag(FingerDragTarget Target, int StepHeight = 0, bool TurnsPages = false);
