// Translated from CombatHex.pas.
using Aow.Engine.Nodes;
using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.World.Hexes;

public class CombatHex(CustomNode? owner) : AbstractHexagon(owner)
{
    public new const int ClassId = 2_229_504;

    private int _imageVariant;
    private readonly byte[] _transitions = new byte[3];

    // CombatHex.pas:174. The test at CombatHex.pas:176 is `in [0, 6, 14]`, and an empty notice (-1) falls outside it.
    public override void TerrainChanged(in HexSpriteTerrainInfo message)
    {
        if (message.TryGetTerrain() is TerrainType terrain && terrain is TerrainType.Water or TerrainType.Ice or TerrainType.Coast)
        {
            if (terrain != TerrainType.Coast)
            {
                int hexLevel = HexLevel;
                int hexY = HexY;
                int hexX = HexX;
                _ = base.Resource.Engine.GamePack.CombatHexes.Place(GetEngine().CombatMap.MapContainer, hexX, hexY, mapLevel: hexLevel, terrainType: message.TryGetTerrain());
            }
            else
            {
                int hexLevel = HexLevel;
                int hexY = HexY;
                int hexX = HexX;
                _ = base.Resource.Engine.GamePack.CombatHexes.Place(GetEngine().CombatMap.MapContainer, hexX, hexY, mapLevel: hexLevel, terrainType: TerrainType.Water);
            }
        }
    }

    // CombatHex.pas:138
    public override void NeighbourTerrainChanged(int hexNumber, in HexSpriteTerrainInfo info)
    {
        if (hexNumber == 0)
        {
            switch (info.HexNumber)
            {
                case 6:
                    UpdateTransition(1);
                    break;
                case 1:
                    UpdateTransition(2);
                    break;
                case 2:
                    UpdateTransition(3);
                    break;
                default:
                    break;
            }
        }
    }

    // CombatHex.pas:148
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        if (Owner.OverlayType != OverlayType.Road)
        {
            (int pixelX, int pixelY) = HexGeometry.HexToPixel(Owner.HexX, Owner.HexY);
            int surfaceX = TacticalArithmetic.Subtract(pixelX, right: pixelXSurface, procedure: "TCombatHexagon.Show");
            int imageX = TacticalArithmetic.Subtract(surfaceX, right: 8, procedure: "TCombatHexagon.Show");
            pixelX = imageX;
            TacticalArithmetic.SubtractFrom(ref pixelY, amount: pixelYSurface, procedure: "TCombatHexagon.Show");
            // The hexagon resources of the game set all have image sequences, and the first slot holds one.
            CustomImageLibrary? imageLibrary = base.Resource.ImageSequenceList!.GetImageSequence(0)!.ImageLibrary;
            ImageDraw.Required(imageLibrary, index: _imageVariant).Show(pixelX, pixelY, lockedSurface);
            imageLibrary = GetResource<Resource>().TransitionLibrary;
            for (int side = 1; side <= 3; side++)
            {
                if (_transitions[side - 1] != NoTransition)
                {
                    int transitionY = TacticalArithmetic.Subtract(pixelY, right: 16, procedure: "TCombatHexagon.Show");
                    int transitionX = TacticalArithmetic.Subtract(pixelX, right: 8, procedure: "TCombatHexagon.Show");
                    ImageDraw.Required(imageLibrary, index: _transitions[side - 1]).Show(transitionX, transitionY, lockedSurface);
                }
            }
        }
    }

    // CombatHex.pas:168
    public override void Activate()
    {
        base.Activate();
        _imageVariant = PresentationRandom.Draw(12).TruncateToByte();
    }

    // CombatHex.pas:73
    public override MapObjectResourceList GetResourceList(GameEngine engine) => engine.GamePack.CombatResources;

    // CombatHex.pas:134
    public override void UpdateTransitions()
    {
        for (int side = 1; side <= 3; side++)
        {
            UpdateTransition(side.TruncateToByte());
        }
    }

    // CombatHex.pas:76
    public void UpdateTransition(int side)
    {
        MapLevel mapLevel = Owner.Owner;
        (int x, int y) = HexGeometry.CenterHexNumberToHex(Owner.HexX, Owner.HexY, hexNumber: TransitionNeighbours[side - 1]);
        if (x >= 0 && y >= 0 && x < mapLevel.Width && y < mapLevel.Height)
        {
            int neighbourTerrainNumber = mapLevel.GetField(x, y).TerrainNumber;
            int terrainType = base.Resource.TerrainList.GetTerrain(0).ToOriginal();
            int? transition = null;
            if (neighbourTerrainNumber != terrainType && neighbourTerrainNumber != 7)
            {
                if (terrainType == 0)
                {
                    transition = neighbourTerrainNumber == 6 ? 10 : neighbourTerrainNumber + 4;
                }
                else
                {
                    if (terrainType == 6)
                    {
                        transition = neighbourTerrainNumber == 0 ? 16 : neighbourTerrainNumber + 10;
                    }
                    else
                    {
                        if (terrainType == 12)
                        {
                            transition = 17;
                        }
                        else
                        {
                            if (terrainType == 10)
                            {
                                if (neighbourTerrainNumber == 12)
                                {
                                    transition = 18;
                                }
                                else
                                {
                                    if (neighbourTerrainNumber == 13)
                                    {
                                        transition = 19;
                                    }
                                    else
                                    {
                                        if (neighbourTerrainNumber == 9)
                                        {
                                            transition = 20;
                                        }
                                    }
                                }
                            }
                            else
                            {
                                if (terrainType == 13)
                                {
                                    if (neighbourTerrainNumber == 12)
                                    {
                                        transition = 21;
                                    }
                                    else
                                    {
                                        if (neighbourTerrainNumber == 10)
                                        {
                                            transition = 22;
                                        }
                                        else
                                        {
                                            if (neighbourTerrainNumber == 9)
                                            {
                                                transition = 23;
                                            }
                                        }
                                    }
                                }
                                else
                                {
                                    transition = terrainType == 9 ? neighbourTerrainNumber == 12 ? 24 : 25 : terrainType - 1;
                                }
                            }
                        }
                    }
                }
            }

            if (transition is { } row)
            {
                int imageIndex = (PresentationRandom.Draw(2) * 3) + (row * 6) + (side - 1);
                // A library file that is not there links no library, and the hexagon has no transition then.
                _transitions[side - 1] = GetResource<Resource>().TransitionLibrary?.GetSafe(imageIndex) is not null ? (byte)imageIndex : NoTransition;
            }
            else
            {
                _transitions[side - 1] = NoTransition;
            }
        }
    }

    // The picture number of a side without a transition.
    private const byte NoTransition = 255;

    private static ReadOnlySpan<byte> TransitionNeighbours => [6, 1, 2];

    public new class Resource(CustomNode? owner) : AbstractHexagonResource(owner)
    {
        public new const int ClassId = 2_229_505;

        public CustomImageLibrary? TransitionLibrary { get; private set; }

        // CombatHex.pas:198
        public override void PlaceOptionsAfterChildren(PlaceOptionsQuery query)
        {
            base.PlaceOptionsAfterChildren(query);
            query.Options = PlaceOptions.Brush | PlaceOptions.DropWhileDown;
        }

        // CombatHex.pas:194. A hexagon of terrain 0 or 6 registers with no control, and neither do
        // the nodes below it.
        public override NodeWalk RegisterWithControlsBeforeChildren()
            => IsUnregisteredTerrain() ? NodeWalk.StopBelow : base.RegisterWithControlsBeforeChildren();

        // CombatHex.pas:194
        public override void RegisterWithControlsAfterChildren()
        {
            if (!IsUnregisteredTerrain())
            {
                base.RegisterWithControlsAfterChildren();
            }
        }

        // CombatHex.pas:194
        public override void AttachToEngineAfterChildren(GameEngine engine)
        {
            base.AttachToEngineAfterChildren(engine);
            TransitionLibrary = GetEngine().GamePack.ImageLibraryManager.LinkToImageLibrary(ImageLibraryManagerCategories.Disk, fileName: "TCombat\\Base_Hex\\CTransHx.ILB");
        }

        private bool IsUnregisteredTerrain()
        {
            int terrainNumber = TerrainList.GetTerrain(0).ToOriginal();
            return (byte)terrainNumber is 0 or 6;
        }

        // CombatHex.pas:207
        public override LibraryImage? GetCellImage()
        {
            LibraryImage? result = null;
            if (ImageSequenceList is not null && ImageSequenceList.Count > 0 && ImageSequenceList.GetImageSequence(0) is not null)
            {
                // The test above found the sequence. A library file that is not there links no library.
                result = ImageSequenceList.GetImageSequence(0)!.ImageLibraryOrNull?.GetSafe(10);
            }

            result ??= base.GetCellImage();

            return result;
        }

        // CombatHex.pas:204
        public override int ResourceUserClassId() => CombatHex.ClassId;

        // CombatHex.pas:191
        public override HexControl HexControl => Engine.GamePack.CombatHexes;

        // CombatHex.pas:188
        public override string ResourceEditName() => "Combat Hexagon";

    }
}
