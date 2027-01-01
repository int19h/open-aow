using Xunit.Abstractions;
namespace Aow.Game.Tests;

/// <summary>Issue 689: the ways out of a defeated or won game.</summary>
public sealed class EventWindowGameOverFlow689Tests(ITestOutputHelper output) : EventWindowGameOver689TestBase(output)
{
    [InstalledCreateFact]
    public Task AFailingScreenLeavesAsTheContinueButtonDoes() => RunAlone(PlayWaysOut);

    [InstalledCreateFact]
    public Task AFailingScreenOfACampaignKeepsTheCampaignAndItsWins() => RunAlone(PlayCampaign);

    [InstalledCreateFact]
    public Task AnEndThatFailsReturnsToTheTitle() => RunAlone(PlayFailingEnd);

    [InstalledCreateFact]
    public Task ASecondReportOfTheDefeatDoesNothing() => RunAlone(PlaySecondReport);

    [InstalledCreateFact]
    public Task AFailingDefeatScreenEndsThatPlayersTurnInHotSeat() => RunAlone(PlayHotSeatDefeat);
}
