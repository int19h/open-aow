using Aow.Game.World.Map;

namespace Aow.Game.Tests;

[Collection("Engine")]
[EngineState]
public sealed class VerdictTests
{
    // A refusal without a text opens no window (issue 733). The mode that reproduces the original shows the empty warning
    // that the original shows. An allowed order shows nothing, also when it carries a note.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OnlyARefusalShowsAWarning(bool emulatesOriginalBugs)
    {
        using EmulatedOriginalBugs emulation = new(emulatesOriginalBugs);
        using IDisposable previousScope = EngineFixture.UseMap(EngineFixture.Engine.StrategicMapOrNull);
        StrategicMap map = new(null, holder: EngineFixture.Engine);
        EngineFixture.SetMap(map);
        List<string?> shown = [];
        map.ShowingMessage += (_, args) => shown.Add(args.Info.Text);

        Assert.True(map.WarnUnlessAllowed(Verdict.Allow));
        Assert.True(map.WarnUnlessAllowed(new Verdict.AllowedWithNote("(waiting)")));
        Assert.Empty(shown);

        Assert.False(map.WarnUnlessAllowed(new Verdict.Refused("Not enough gold")));
        Assert.False(map.WarnUnlessAllowed(new Verdict.Refused()));
        Assert.Equal(emulatesOriginalBugs ? ["Not enough gold", ""] : ["Not enough gold"], shown);
    }
}
