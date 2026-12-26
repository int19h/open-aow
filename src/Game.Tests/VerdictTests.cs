using Aow.Game.World.Map;

namespace Aow.Game.Tests;

[Collection("Engine")]
[EngineState]
public sealed class VerdictTests
{
    // A refusal without a text still shows a warning, an empty one, as the original does. An allowed order shows
    // nothing, also when it carries a note.
    [Fact]
    public void OnlyARefusalShowsAWarning()
    {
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
        Assert.Equal(["Not enough gold", ""], shown);
    }
}
