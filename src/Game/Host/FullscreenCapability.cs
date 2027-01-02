namespace Aow.Game.Host;

/// <summary>How the video dialog presents the full-screen control. Hidden is a phone, ReadOnly is an iPad whose system owns the mode, and Changeable lets the player switch.</summary>
public enum FullscreenCapability : byte
{
    Hidden = 0,
    ReadOnly = 1,
    Changeable = 2,
}
