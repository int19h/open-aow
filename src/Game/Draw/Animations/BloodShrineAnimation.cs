// Translated from BloodShrine.pas.
using Aow.Engine.Nodes;

namespace Aow.Game.Draw.Animations;

public sealed class BloodShrineAnimation(CustomNode? owner, ShowAnimationEvent? show = null) : Animation(owner, show: show)
{
    public BloodShrineAnimation(CustomNode? owner) : this(owner, show: null)
    {
    }

    // BloodShrine.pas line 59. The blessing ends after this frame.
    private const int LastFrame = 20;

    // BloodShrine.pas:56
    public override void NewFrame()
    {
        base.NewFrame();
        if (FrameCounter > LastFrame)
        {
            Dispose();
        }
    }

    // BloodShrine.pas:53
    public override AnimationControlModes AnimationControlMode() => AnimationControlModes.LinkToNewFrame | AnimationControlModes.OwnedByMap;

}
