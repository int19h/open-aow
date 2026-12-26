using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.Magic.Spells;
using Aow.Game.World.Map;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 719. Conceal Area draws its particles from a center that only the high detail branch
/// computes. Two positions of the view are compared at each detail level. The draws of
/// PresentationRandom stay in the same order.
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class ConcealAreaDetailTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void ParticlesFollowBothViewsAtEveryDetail(int detail)
    {
        using EmulatedOriginalBugs emulation = new(isOn: false);
        (List<(int X, int Y)> near, List<(int X, int Y)> far) = DrawBothViews(detail);
        Assert.NotEmpty(near);
        Assert.Equal(near.Count, far.Count);
        for (int i = 0; i < near.Count; i++)
        {
            Assert.Equal(near[i].X - 64, far[i].X);
            Assert.Equal(near[i].Y - 46, far[i].Y);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void EmulatedParticlesStayAtTheCornerBelowHighDetail(int detail)
    {
        using EmulatedOriginalBugs emulation = new(isOn: true);
        (List<(int X, int Y)> near, List<(int X, int Y)> far) = DrawBothViews(detail);
        Assert.NotEmpty(near);
        Assert.Equal(near, far);
    }

    private static (List<(int X, int Y)> Near, List<(int X, int Y)> Far) DrawBothViews(int detail)
    {
        MemberNames.Field(typeof(GameEngine), name: nameof(GameEngine.AnimationDetail))!.SetValue(EngineFixture.Engine, value: detail);
        StrategicMap map = new(null, holder: EngineFixture.Engine) { InitialRandomSeed = 12_345 };
        using IDisposable mapScope = EngineFixture.UseMap(map);
        SpellControl control = EngineFixture.Engine.GamePack.SpellControl;
        int previous = control.RegisteredSpells.Count;
        Watcher spell = new(null, holder: EngineFixture.Engine);
        RecordingImage image = new();
        try
        {
            while (control.RegisteredSpells.Count <= SpellId.Watcher.Value)
            {
                control.RegisteredSpells.Add(null);
            }

            Assert.Null(control.RegisteredSpells[SpellId.Watcher.Value]);
            control.RegisteredSpells[SpellId.Watcher.Value] = spell;
            CustomImageLibrary library = new(null);
            library.Add(image);
            ImageSequence sequence = new(spell.CastImages);
            MemberNames.Field(typeof(ImageSequence), name: nameof(ImageSequence.ImageLibrary))!.SetValue(sequence, value: library);
            _ = spell.CastImages.Add(sequence);
            List<(int X, int Y)> near = Draw(image, pixelXSurface: 16, pixelYSurface: 24);
            List<(int X, int Y)> far = Draw(image, pixelXSurface: 80, pixelYSurface: 70);
            return (near, far);
        }
        finally
        {
            if (control.RegisteredSpells.Count > SpellId.Watcher.Value && ReferenceEquals(control.RegisteredSpells[SpellId.Watcher.Value], spell))
            {
                control.RegisteredSpells[SpellId.Watcher.Value] = null;
            }

            while (control.RegisteredSpells.Count > previous)
            {
                control.RegisteredSpells.RemoveAt(control.RegisteredSpells.Count - 1);
            }

            spell.Dispose();
        }
    }

    private static List<(int X, int Y)> Draw(RecordingImage image, int pixelXSurface, int pixelYSurface)
    {
        image.Draws.Clear();
        ConcealAreaHexSprite sprite = new(null) { Holder = EngineFixture.Engine };
        MemberNames.Field(typeof(ConcealAreaHexSprite), name: "_x")!.SetValue(sprite, value: 4);
        MemberNames.Field(typeof(ConcealAreaHexSprite), name: "_y")!.SetValue(sprite, value: 2);
        MemberNames.Field(typeof(ConcealAreaHexSprite), name: "_layer")!.SetValue(sprite, value: 0);
        MemberNames.Field(typeof(ConcealAreaHexSprite), name: "_frame")!.SetValue(sprite, value: 0);
        LockedSurface surface = default;
        sprite.Show(pixelXSurface, pixelYSurface, lockedSurface: surface);
        return [.. image.Draws];
    }

    private sealed class RecordingImage() : LibraryImage(null!)
    {
        public List<(int X, int Y)> Draws { get; } = [];

        public override void Show(int x, int y, in LockedSurface surface) => Draws.Add((x, y));
    }
}
