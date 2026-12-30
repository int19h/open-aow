// Translated from CombatRoad.pas.
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.World.Hexes;

public class CombatRoad(CustomNode? owner) : AbstractRoad(owner)
{

    // CombatRoad.pas:51
    public new const int ClassId = 2_229_506;

    private readonly byte[] _images = new byte[HexGeometry.NeighborCount + 1];

    // main image, neighbour images
    // CombatRoad.pas:108
    public override void NeighbourTerrainChanged(int hexNumber, in HexSpriteTerrainInfo message)
    {
        if (hexNumber == 0)
        {
            UpdateTransition(message.HexNumber.TruncateToByte());
        }
    }

    // CombatRoad.pas:113
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        (int x, int y) = HexGeometry.HexToPixel(Owner.HexX, Owner.HexY);
        int surfaceX = TacticalArithmetic.Subtract(x, right: pixelXSurface, procedure: "TCombatRoad.Show");
        int imageX = TacticalArithmetic.Subtract(surfaceX, right: HexGeometry.PixelOrigin, procedure: "TCombatRoad.Show");
        x = imageX;
        TacticalArithmetic.SubtractFrom(ref y, amount: pixelYSurface, procedure: "TCombatRoad.Show");
        // The road resources of the game set all have image sequences, and the first slot holds one.
        CustomImageLibrary? imageLibrary = base.Resource.ImageSequenceList![0]!.ImageLibrary;
        ImageDraw.Required(imageLibrary, index: _images[0]).Show(x, y, lockedSurface);
        for (int i = 1; i <= HexGeometry.NeighborCount; i++)
        {
            if (_images[i] != NoTransition)
            {
                int transitionY = TacticalArithmetic.Subtract(y, right: 16, procedure: "TCombatRoad.Show");
                int transitionX = TacticalArithmetic.Subtract(x, right: 8, procedure: "TCombatRoad.Show");
                ImageDraw.Required(imageLibrary, index: _images[i]).Show(transitionX, transitionY, lockedSurface);
            }
        }
    }

    // CombatRoad.pas:127
    public override void Activate()
    {
        base.Activate();
        int random = PresentationRandom.Draw(12);
        _images[0] = (byte)(random + 10);
    }

    // CombatRoad.pas:54
    public override MapObjectResourceList GetResourceList(GameEngine engine) => engine.GamePack.CombatResources;

    // CombatRoad.pas:57. The border test reads the stored terrain number, and -1 is not the border.
    public override bool CanPlace(MapContainer mapContainer, int hexX, int hexY, int hexLevel) => hexX >= 0 && hexY >= 0 && hexLevel >= 0 && hexX < mapContainer.Width && hexY < mapContainer.Height && hexLevel < mapContainer.LevelCount && !(mapContainer.GetField(hexX, hexY, hexLevel).OverlayType == OverlayType.Road || mapContainer.GetField(hexX, hexY, hexLevel).TerrainNumber == TerrainType.Border.ToOriginal());

    // CombatRoad.pas:66
    public override bool PlaceHex(MapContainer mapContainer, int hexX, int hexY, int hexLevel)
    {
        MapField mapField = mapContainer.GetField(hexX, hexY, hexLevel);
        HexSprite? oldRoad = mapField.FindHexSprite(typeof(AbstractRoad));
        oldRoad?.Dispose();

        return base.PlaceHex(mapContainer, hexX, hexY, hexLevel);
    }

    // CombatRoad.pas:101
    public override void UpdateTransitions()
    {
        for (int hexNumber = 1; hexNumber <= HexGeometry.NeighborCount; hexNumber++)
        {
            UpdateTransition(hexNumber.TruncateToByte());
        }
    }

    // CombatRoad.pas:77
    public void UpdateTransition(int hexNumber)
    {
        MapLevel mapLevel = Owner.Owner;
        (int x, int y) = HexGeometry.CenterHexNumberToHex(Owner.HexX, Owner.HexY, hexNumber);
        if (x >= 0 && y >= 0 && x < mapLevel.Width && y < mapLevel.Height)
        {
            OverlayType? overlay = mapLevel.GetField(x, y).OverlayType;
            if (overlay != OverlayType.Road)
            {
                switch (hexNumber)
                {
                    case 1:
                        int northVariant = PresentationRandom.Draw(2);
                        _images[hexNumber] = (byte)((northVariant * 3) + 1);
                        break;
                    case 2:
                        int northeastVariant = PresentationRandom.Draw(2);
                        _images[hexNumber] = (byte)((northeastVariant * 3) + 2);
                        break;
                    case 3:
                        _images[hexNumber] = 6;
                        break;
                    case 4:
                        _images[hexNumber] = 7;
                        break;
                    case 5:
                        _images[hexNumber] = 8;
                        break;
                    case 6:
                        int northwestVariant = PresentationRandom.Draw(2);
                        _images[hexNumber] = (byte)(northwestVariant * 3);
                        break;
                    default:
                        break;
                }
            }
            else
            {
                _images[hexNumber] = NoTransition;
            }
        }
    }

    // The picture number of a side without a transition.
    private const byte NoTransition = 255;

    public new class Resource(CustomNode? owner) : AbstractRoadResource(owner)
    {
        // CombatRoad.pas:147
        public override void PlaceOptionsAfterChildren(PlaceOptionsQuery query)
        {
            base.PlaceOptionsAfterChildren(query);
            query.Options = PlaceOptions.Brush | PlaceOptions.DropWhileDown;
        }

        // CombatRoad.pas:133
        public new const int ClassId = 2_229_507;

        // CombatRoad.pas:153
        public override LibraryImage? GetCellImage()
        {
            LibraryImage? result = null;
            if (ImageSequenceList is not null && ImageSequenceList.Count > 0 && ImageSequenceList.ItemOrNull(0) is not null)
            {
                // The test above found the sequence. A library file that is not there links no library.
                result = ImageSequenceList[0]!.ImageLibraryOrNull?.GetSafe(10);
            }

            result ??= base.GetCellImage();

            return result;
        }

        // CombatRoad.pas:150
        public override int ResourceUserClassId() => CombatRoad.ClassId;

        // CombatRoad.pas:139
        public override RoadControl RoadControl => Engine.GamePack.CombatRoads;

        // CombatRoad.pas:136
        public override string ResourceEditName() => "Combat Road";

    }
}
