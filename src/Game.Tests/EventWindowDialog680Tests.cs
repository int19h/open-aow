using Xunit.Abstractions;
namespace Aow.Game.Tests;

/// <summary>Issue 680: event dialogs keep their first log and report player defeat.</summary>
public sealed class EventWindowDialog680Tests(ITestOutputHelper output) : EventWindowLock680TestBase(output)
{
    [InstalledCreateFact]
    public Task APlayerWhoFallsSeesTheDefeatFirst() => RunAlone(PlayFall);

    [InstalledCreateFact]
    public Task ALogThatTakesAnOpenWindowReportsTheFirstOne() => RunAlone(PlaySecondLogs);
}
