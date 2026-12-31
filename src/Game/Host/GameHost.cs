using System.Diagnostics.CodeAnalysis;

namespace Aow.Game.Host;

// AoWUnit.pas:184 stores these values in DelayedEvent. None waits. The next frame runs the other two.
public enum DeferredSetupAction
{
    None = 0,
    PlayerSetupDone = 1,
    OpenSelectedGame = 2,
}

public static class GameHost
{
    // The host sets it before the game starts. A test and a tool run without one.
    [AllowNull]
    public static IGameHost MainForm { get; set; }

    public static IGameHost? MainFormOrNull => MainForm;

    public static DeferredSetupAction DeferredSetupAction { get; set; }
}
