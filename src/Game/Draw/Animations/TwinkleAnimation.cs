// Translated from Animation.pas.
using System.Diagnostics.CodeAnalysis;
using Aow.Engine.Nodes;
using Aow.Game.Draw.Images;
using Aow.Game.Magic.Abilities;
using Aow.Game.World;
using Aow.Game.World.Map;
using static Aow.Rtl.DelphiRounding;

namespace Aow.Game.Draw.Animations;

// sequence, particle count, radius, lifetime, random start delay, mode
public sealed class TwinkleAnimation : Animation
{
    public TwinkleAnimation(CustomNode? owner) : base(owner) => AnimationLevel = MapObject.AboveForegroundSpriteLevel;

    // Animation.pas line 562. The rotate mode adds these degrees on each frame.
    private const int RotateDegreesPerFrame = 4;

    private ImageSequence? _imageSequence;
    private int _count;
    private int _radius;
    private int _duration;
    private int _startDelay;

    [field: SuppressMessage("Style", "IDE0032:Use auto property", Justification = "Construction snapshots record this field, and an auto property changes the recorded name.")]
    internal TwinkleModes Mode { get; private set; }

    // Animation.pas:538
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        int oldSeed = PresentationRandom.Seed;
        (int x, int y) = HexGeometry.HexToPixel(Location.X, Location.Y);
        pixelXSurface = x - pixelXSurface + 16;
        pixelYSurface = y - pixelYSurface + 16;
        int hexX = HexX;
        int hexY = HexY;
        PresentationRandom.Seed = hexX + Engine.StrategicMap.InitialRandomSeed + (hexY * 3);
        for (int i = 0, last = _count - 1; i <= last; i++)
        {
            int radius = PresentationRandom.Draw(_radius);
            int angle = PresentationRandom.Draw(EffectPaths.FullCircleDegrees);
            int delay = PresentationRandom.Draw(_startDelay);
            if (FrameCounter - delay >= 0)
            {
                if (Mode.Contains(TwinkleModes.Expand))
                {
                    radius = Round((double)(radius * FrameCounter) / _duration) + (radius / 2);
                }

                if (Mode.Contains(TwinkleModes.Explode))
                {
                    radius += Round((FrameCounter - delay) * (FrameCounter - delay));
                }

                if (Mode.Contains(TwinkleModes.Implode))
                {
                    radius += Round(_duration - (FrameCounter - delay));
                }

                if (Mode.Contains(TwinkleModes.Rotate))
                {
                    angle += FrameCounter * RotateDegreesPerFrame;
                }

                (int deltaX, int deltaY) = AbilityRules.PolarToCartesian(angle, radius);
                ImageSequence? sequence = _imageSequence;
                while (sequence is not null)
                {
                    int index = sequence.GetUnloopedFrameIndex(FrameCounter - delay);
                    if (ImageDraw.Optional(sequence.ImageLibrary, index: index) is { } drawnImage)
                    {
                        drawnImage.Show(pixelXSurface + sequence.OffsetX + deltaX, pixelYSurface + sequence.OffsetY + deltaY, lockedSurface);
                    }

                    sequence = sequence.Next;
                }
            }
        }

        PresentationRandom.Seed = oldSeed;
        if (FrameCounter >= _duration)
        {
            Dispose();
        }
    }

    // Animation.pas:575
    public void Setup(ImageSequence? sequence, TwinkleModes mode, int count, int radius, int duration, int startDelay)
    {
        _imageSequence = sequence;
        _count = count;
        _radius = radius;
        Mode = mode;
        _startDelay = startDelay;
        _duration = duration;
    }
}
