namespace Aow.Game.Host;

/// <summary>The system-owned mobile window. Null except on iOS.</summary>
public interface ISystemWindow
{
    /// <summary>Whether the system window fills the screen. This is the read-only state shown in Video Settings.</summary>
    bool FillsScreen { get; }

    /// <summary>The current screen in physical pixels, in its present orientation.</summary>
    (int Width, int Height) ScreenPixels { get; }

    /// <summary>Sets the smallest window size in physical pixels.</summary>
    void SetSmallest(int width, int height);
}
