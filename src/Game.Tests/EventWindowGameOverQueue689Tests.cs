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

/// <summary>Issue 689: event queue and overlay cleanup at the end of a game.</summary>
public sealed class EventWindowGameOverQueue689Tests(ITestOutputHelper output) : EventWindowGameOver689TestBase(output)
{
    [InstalledCreateFact]
    public Task ATurnEndsWhenAWaitingCallbackFails() => RunAlone(PlayFailingCallbackAtTheEndOfATurn);

    [InstalledCreateFact]
    public Task AFailingShowDropsTheOverlayOfTheWindowThatItClosed() => RunAlone(PlayClosedWindow);

    [InstalledCreateFact]
    public Task AFailingDefeatScreenGivesTheScreenSizeBack() => RunAlone(PlayScreenSize);

    [InstalledCreateFact]
    public Task ASecondShowGameOverReplacesTheFirst() => RunAlone(PlaySecondShow);

    [InstalledCreateFact]
    public Task AClearOfTheEventQueueRunsEveryCallback() => RunAlone(PlayClear);

    [InstalledCreateFact]
    public Task AFailingFastBattleReturnsTheOverlay() => RunAlone(PlayFastBattle);

    [InstalledCreateFact]
    public Task EmulationKeepsAFailingDefeatScreen() => RunAlone(PlayDefeatEmulation);

    [InstalledCreateFact]
    public Task EmulationKeepsAnUnguardedEventQueueClear() => RunAlone(PlayClearEmulation);
}
