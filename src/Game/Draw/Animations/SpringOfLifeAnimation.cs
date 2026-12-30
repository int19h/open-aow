// Translated from Spring.pas.
using Aow.Engine.Nodes;

namespace Aow.Game.Draw.Animations;

public sealed class SpringOfLifeAnimation(CustomNode? owner, ShowAnimationEvent? show = null) : Animation(owner, show: show)
{
    public SpringOfLifeAnimation(CustomNode? owner) : this(owner, show: null)
    {
    }

    // Spring.pas line 61. The blessing ends after this frame.
    private const int LastFrame = 20;

    // Spring.pas:64
    public override void NewFrame()
    {
        base.NewFrame();
        if (FrameCounter > LastFrame)
        {
            Dispose();
        }
    }

    // Spring.pas:59
    public override AnimationControlModes AnimationControlMode() => s_springMode;

    private static readonly AnimationControlModes s_springMode = AnimationControlModes.LinkToNewFrame | AnimationControlModes.OwnedByMap;

}
