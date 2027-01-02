using System.Text;
using Aow.Game.Combat;
using Aow.Game.Commands;
using Aow.Game.Events;
using Aow.Game.Saves;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Platform;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

public sealed class ResumeEligibilityTests(ITestOutputHelper output) : IsolatedGameTestBase(output)
{
    [Fact]
    public Task BackgroundWritesOnlyAtAnIdleHumanStrategicTurn() => RunAlone(Play);

    private static void Play(MainForm form, StringBuilder report)
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        Assert.True(ResumeSave.CanWrite(form.UI.Engine, hasOpenDialog: false));
        Assert.False(ResumeSave.CanWrite(form.UI.Engine, hasOpenDialog: true));

        using (CombatMap combat = new(owner: map))
        {
            map.CombatMap = combat;
            Assert.False(ResumeSave.CanWrite(form.UI.Engine, hasOpenDialog: false));
            map.CombatMap = null;
        }

        PlayerId? seat = map.SeatedPlayer;
        map.Players[seat].PlayerType = PlayerType.Cpu1;
        Assert.False(ResumeSave.CanWrite(form.UI.Engine, hasOpenDialog: false));
        map.Players[seat].PlayerType = PlayerType.Human;

        SaveGameTokenEvent queued = new(null) { Holder = map };
        map.TokenManager.TokenExecutor.ActiveTokenControl!.AddEvent(queued);
        Assert.False(ResumeSave.CanWrite(form.UI.Engine, hasOpenDialog: false));
        map.TokenManager.TokenExecutor.ActiveTokenControl.ClearEvents();

        MessageEventLog waiting = new(null, holder: map);
        map.TriggerExecuteEventLog(waiting, isImmediate: false, done: null);
        Assert.False(ResumeSave.CanWrite(form.UI.Engine, hasOpenDialog: false));
        map.ClearExecuteEventLogBuffer();

        void SetStatus(HexSpriteEngineStatuses status) => typeof(GameEngine).GetProperty(nameof(GameEngine.Status))!.GetSetMethod(nonPublic: true)!.Invoke(form.UI.Engine, parameters: [status]);
        SetStatus(form.UI.Engine.Status | HexSpriteEngineStatuses.LoadingHsm);
        Assert.False(ResumeSave.CanWrite(form.UI.Engine, hasOpenDialog: false));
        SetStatus(form.UI.Engine.Status & ~HexSpriteEngineStatuses.LoadingHsm);
        SetStatus(form.UI.Engine.Status | HexSpriteEngineStatuses.SavingHsm);
        Assert.False(ResumeSave.CanWrite(form.UI.Engine, hasOpenDialog: false));
        SetStatus(form.UI.Engine.Status & ~HexSpriteEngineStatuses.SavingHsm);

        form.UI.Engine.CloseHsm(null);
        Assert.False(ResumeSave.CanWrite(form.UI.Engine, hasOpenDialog: false));
    }
}
