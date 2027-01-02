namespace Aow.Game.Host;

/// <summary>What became of the place where a gesture of the wheel started.</summary>
public enum GesturePlace
{
    /// <summary>The same window is there, in the same scene and turn.</summary>
    Same,

    /// <summary>The window closed, or another one covers the place.</summary>
    WindowGone,

    /// <summary>The map, the battle, the day or the player at the screen is another one.</summary>
    SceneChanged,
}
