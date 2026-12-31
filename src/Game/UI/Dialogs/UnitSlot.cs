namespace Aow.Game.UI.Dialogs;

/// <summary>The slot for a unit in the dialogs that show units side by side. The places count from the corner of the slot.</summary>
internal static class UnitSlot
{
    /// <summary>The opening of the slot. Nothing of the unit shows outside it.</summary>
    internal const int OpeningLeft = 5;
    internal const int OpeningTop = 4;
    internal const int OpeningRight = 46;
    internal const int OpeningBottom = 56;

    /// <summary>The middle of the background picture.</summary>
    internal const int CenterX = 25;
    internal const int CenterY = 30;

    /// <summary>The place in the picture of a unit that stands on the middle of the slot.</summary>
    internal const int UnitCenterX = 33;
    internal const int UnitCenterY = 35;

    /// <summary>The picture of a unit starts this far left of the corner of its slot and above it.</summary>
    internal const int UnitShiftX = UnitCenterX - CenterX;
    internal const int UnitShiftY = UnitCenterY - CenterY;
}
