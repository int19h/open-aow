namespace Aow.Game.UI.Dialogs;

/// <summary>The picture of a place on a map, or of a town, inside a dialog.</summary>
internal static class MapPicture
{
    /// <summary>The outer pixels of a map never show in the picture.</summary>
    internal const int HiddenEdge = 16;

    /// <summary>An arrow key moves the picture by this many pixels.</summary>
    internal const int KeyStep = 16;

    /// <summary>The place of the picture on the map, in both directions, when no object says what stands in its middle.</summary>
    internal const int DefaultPosition = 800;
}
