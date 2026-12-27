// Translated from HSEngine.pas.
using Aow.Engine.Nodes;
using Aow.Formats.Tree;

namespace Aow.Game.World;

// FdXImage, FdYImage (the image offset, ids 12 and 13), FdXmainP, FdYmainP (the main point, ids
// 14 and 15, part of the show priority offset)
public class MultiHexMapObjectResource : MapObjectResource
{
    public new const int ClassId = 65_877;

    public MultiHexMapObjectResource(CustomNode? owner) : base(owner)
    {
        SetMainPointOffsetX(16);
        SetMainPointOffsetY(32);
    }

    // MAPOBJ.PAS:1256. A load stores the offsets and does not recompute the show priority.
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        ImageOffsetX = persister.Int32("ImageOffsetX", value: ImageOffsetX);
        ImageOffsetY = persister.Int32("ImageOffsetY", value: ImageOffsetY);
        MainPointOffsetX = persister.Int32("MainPointOffsetX", value: MainPointOffsetX);
        MainPointOffsetY = persister.Int32("MainPointOffsetY", value: MainPointOffsetY);
    }

    // MAPOBJ.PAS:1244
    public virtual void SetMainPointOffsetX(int offsetX)
    {
        MainPointOffsetX = offsetX;
        CalculateShowPriorityOffset(MainPointOffsetX, MainPointOffsetY, Level);
    }

    // MAPOBJ.PAS:1250
    public virtual void SetMainPointOffsetY(int offsetY)
    {
        MainPointOffsetY = offsetY;
        CalculateShowPriorityOffset(MainPointOffsetX, MainPointOffsetY, Level);
    }

    public int ImageOffsetX { get; private set; }
    public int ImageOffsetY { get; private set; }
    public int MainPointOffsetX { get; private set; }
    public int MainPointOffsetY { get; private set; }
}
