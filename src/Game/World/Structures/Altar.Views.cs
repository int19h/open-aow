using Aow.Game.Session;

namespace Aow.Game.World.Structures;

public partial class Altar
{
    protected override StructureView OwnerPanel() => StructureView.Altar;

    // Starts targeting a storm, or cancels the targeting under way.
    public override StructureView InfoButton(PlayerId? viewer)
    {
        if (!Targeting)
        {
            if (CanTarget() is Verdict.Refused refused)
            {
                GetEngine().StrategicMap.ShowWarning(refused.Reason ?? "");
            }
            else
            {
                _ = Target();
            }
        }
        else
        {
            _ = CancelTargeting();
        }

        return StructureView.None;
    }
}
