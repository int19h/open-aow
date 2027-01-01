using System.Reflection;
using System.Text;
using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;
using Aow.Platform;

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
