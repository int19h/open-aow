using Xunit.Abstractions;
namespace Aow.Game.Tests;

/// <summary>Issue 680: battles and failures leave the event queue unlocked.</summary>
public sealed class EventWindowLock680Tests(ITestOutputHelper output) : EventWindowLock680TestBase(output)
{
    [InstalledCreateFact]
    public Task ABattleThatEndsWithNobodySeatedKeepsTheTurnWindow() => RunAlone(PlayEmptySeat);

    [InstalledCreateFact]
    public Task AWindowThatFailsLetsTheQueueGoOn() => RunAlone(PlayFailures);

    [InstalledCreateFact]
    public Task TheEmulationKeepsTheLocksOfTheOriginal() => RunAlone(PlayLockEmulation);
}
