using System.Reflection;
using System.Text;
using Aow.Formats;
using Aow.Game.Audio;
using Aow.Game.Events;
using Aow.Game.Net;
using Aow.Game.Saves;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Platform;
using Microsoft.Extensions.Logging;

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
