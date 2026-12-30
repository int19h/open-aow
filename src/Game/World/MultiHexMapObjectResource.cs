// Translated from HSEngine.pas.
using Aow.Engine.Nodes;
using Aow.Formats.Tree;
using Aow.Game.World.Map;

namespace Aow.Game.World;

// FdXImage, FdYImage (the image offset, ids 12 and 13), FdXmainP, FdYmainP (the main point, ids
// 14 and 15, part of the show priority offset)
public class MultiHexMapObjectResource : MapObjectResource
{
    public new const int ClassId = 65_877;

    public MultiHexMapObjectResource(CustomNode? owner) : base(owner)
    {
        MainPointOffsetX = HexGeometry.ColumnPixels / 2;
        MainPointOffsetY = HexGeometry.RowPixels;
    }

    // MAPOBJ.PAS:1256. A load stores the offsets and does not recompute the show priority.
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        ImageOffsetX = persister.Int32("ImageOffsetX", value: ImageOffsetX);
        ImageOffsetY = persister.Int32("ImageOffsetY", value: ImageOffsetY);
        _mainPointOffsetX = persister.Int32("MainPointOffsetX", value: _mainPointOffsetX);
        _mainPointOffsetY = persister.Int32("MainPointOffsetY", value: _mainPointOffsetY);
    }

    public int ImageOffsetX { get; private set; }
    public int ImageOffsetY { get; private set; }

    private int _mainPointOffsetX;
    private int _mainPointOffsetY;

    // MAPOBJ.PAS:1244
    public virtual int MainPointOffsetX
    {
        get => _mainPointOffsetX;
        set
        {
            _mainPointOffsetX = value;
            CalculateShowPriorityOffset(MainPointOffsetX, MainPointOffsetY, Level);
        }
    }

    // MAPOBJ.PAS:1250
    public virtual int MainPointOffsetY
    {
        get => _mainPointOffsetY;
        set
        {
            _mainPointOffsetY = value;
            CalculateShowPriorityOffset(MainPointOffsetX, MainPointOffsetY, Level);
        }
    }
}
