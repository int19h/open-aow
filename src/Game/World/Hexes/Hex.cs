// Translated from Hexagon.pas and AoWHex.pas.
using Aow.Engine.Nodes;
using Aow.Game.Draw;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.World.Hexes;

// { The Hexagon unit of HSEPack.dpl: the plain terrain hexagon (THexagon, ClassID $20152) drawn from
//   the first image of its resource's image library, with the transitions to the neighbour terrain
//   on three sides from HexTrans.ILB (THexagonResource, ClassID $20153). }
// FTransitions (the transition image of the sides 0.2), FTransitionSides (bits 0.2: the sides
// with a transition, bits 3.5: the shifted variants)
public class Hex(CustomNode? owner) : AbstractHexagon(owner)
{
    public new const int ClassId = 131_410;

    protected internal byte[] Transitions { get; } = new byte[3];

    protected internal int TransitionSides { get; private set; }

    // Hexagon.pas:52
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        (int pixelX, int pixelY) = HexGeometry.HexToPixel(Owner.HexX, Owner.HexY);
        GetResource<HexagonResource>().Show(pixelX - pixelXSurface - 8, pixelY - pixelYSurface, lockedSurface, hex: this);
    }

    // Hexagon.pas:74
    public override void UpdateTransitions()
    {
        for (int sideOrdinal = 0; sideOrdinal <= 2; sideOrdinal++)
        {
            int side = sideOrdinal.TruncateToByte();
            UpdateTransition(side);
        }
    }

    // AoWHex.pas:119. The guard compares original numbers, as AoWHex.pas:123 does: Keep and an empty notice are
    // both -1, so the body stays idle where the original did. A notice with no terrain is not a replacement
    // candidate (issue 548, docs/specs/deviations.md section 56), so a value cell stays as it is.
    public override void ChangeTerrain(in HexSpriteTerrainInfo message)
    {
        if (message.HexNumber == 0 && message.TerrainNumber >= 0 && GetTerrain(0).ToOriginal() != message.TerrainNumber)
        {
            int classId = base.Resource.EngineClass.ClassId;
            MapObjectResource? replacement = GetEngine().GamePack.HexControl.GetRandomResource(terrainType: message.TerrainNumber, classId);
            if (replacement is not null)
            {
                SetResource(replacement);
                UpdateTransitions();
                GetEngine().StrategicMap.InvalidateStaticScene(Owner.HexX, Owner.HexY, Owner.HexLevel);
            }
            else
            {
                int hexLevel = HexLevel;
                int hexY = HexY;
                int hexX = HexX;
                _ = base.Resource.Engine.GamePack.HexControl.Place(GetEngine().StrategicMap.MapContainer, hexX, hexY, mapLevel: hexLevel, terrainType: message.TerrainNumber);
            }
        }
    }

    // AoWHex.pas:139. The test at AoWHex.pas:141 is `in [0, 6, 14]`, and an empty notice (-1) falls outside it.
    public override void TerrainChanged(in HexSpriteTerrainInfo message)
    {
        if (message.TryGetTerrain() is TerrainType terrain && terrain is TerrainType.Water or TerrainType.Ice or TerrainType.Coast)
        {
            if (terrain != TerrainType.Coast)
            {
                int hexLevel = HexLevel;
                int hexY = HexY;
                int hexX = HexX;
                _ = base.Resource.Engine.GamePack.HexControl.Place(GetEngine().StrategicMap.MapContainer, hexX, hexY, mapLevel: hexLevel, terrainType: message.TerrainNumber);
            }
            else
            {
                int hexLevel = HexLevel;
                int hexY = HexY;
                int hexX = HexX;
                _ = base.Resource.Engine.GamePack.HexControl.Place(GetEngine().StrategicMap.MapContainer, hexX, hexY, mapLevel: hexLevel, terrainType: 0);
            }
        }
    }

    // AoWHex.pas:109
    public override void NeighbourTerrainChanged(int hexNumber, in HexSpriteTerrainInfo info)
    {
        if (hexNumber == 0)
        {
            switch (info.HexNumber)
            {
                case 6:
                    UpdateTransition(0);
                    break;
                case 1:
                    UpdateTransition(1);
                    break;
                case 2:
                    UpdateTransition(2);
                    break;
                default:
                    break;
            }
        }
    }

    // The picture number of a side without a transition.
    protected const byte NoTransition = 255;

    // AoWHex.pas:150 (Hexagon.pas:70 is empty)
    public virtual void UpdateTransition(int side)
    {
        bool isShifted = false;
        Transitions[side] = NoTransition;
        TransitionSides &= SideClear[side];
        MapLevel mapLevel = Owner.Owner;
        (int neighbourHexX, int neighbourHexY) = HexGeometry.HexNumberToHex(SideHexNumber[side]);
        (neighbourHexX, neighbourHexY) = HexGeometry.TranslateHex(0, 0, Owner.HexX, Owner.HexY, neighbourHexX, neighbourHexY);
        if (neighbourHexX >= 0 && neighbourHexY >= 0 && mapLevel.Width > neighbourHexX && mapLevel.Height > neighbourHexY)
        {
            // A neighbour without a terrain yet reads -1, as in the original, so the test below skips it
            // while the map is set up (AoWHex.pas:150).
            int neighbourTerrainNumber = mapLevel.GetField(neighbourHexX, neighbourHexY).TerrainNumber;
            int ownTerrainNumber = GetTerrain(0).ToOriginal();
            if (ownTerrainNumber != neighbourTerrainNumber && ownTerrainNumber >= 0 && neighbourTerrainNumber is >= 0 and not 8 and not 7 and not 15 && ownTerrainNumber != 15)
            {
                if (ownTerrainNumber == 9)
                {
                    if (neighbourTerrainNumber is 10 or 13)
                    {
                        int random = PresentationRandom.Draw(3);
                        Transitions[side] = (byte)((random * 3) + side + 182);
                    }
                    else
                    {
                        if (neighbourTerrainNumber is not 8 and not 7)
                        {
                            Transitions[side] = (byte)(side + 147);
                            isShifted = true;
                        }
                    }
                }
                else
                {
                    if (neighbourTerrainNumber == 9)
                    {
                        if (ownTerrainNumber is 10 or 13)
                        {
                            int random = PresentationRandom.Draw(3);
                            Transitions[side] = (byte)((random * 3) + side + 182);
                        }
                        else
                        {
                            if (ownTerrainNumber is not 8 and not 7)
                            {
                                Transitions[side] = (byte)(side + 144);
                            }
                        }
                    }
                    else
                    {
                        if (ownTerrainNumber == 13)
                        {
                            if (neighbourTerrainNumber == 10)
                            {
                                Transitions[side] = (byte)(side + 208);
                            }
                            else
                            {
                                Transitions[side] = (byte)(side + 217);
                                isShifted = true;
                            }
                        }
                        else
                        {
                            if (neighbourTerrainNumber == 13)
                            {
                                if (ownTerrainNumber == 10)
                                {
                                    Transitions[side] = (byte)(side + 211);
                                    isShifted = true;
                                }
                                else
                                {
                                    Transitions[side] = (byte)(side + 214);
                                }
                            }
                            else
                            {
                                if (ownTerrainNumber == 10)
                                {
                                    Transitions[side] = (byte)(side + 163);
                                    isShifted = true;
                                }
                                else
                                {
                                    if (neighbourTerrainNumber == 10)
                                    {
                                        Transitions[side] = (byte)(side + 160);
                                    }
                                    else
                                    {
                                        if (neighbourTerrainNumber is not 0 and not 6)
                                        {
                                            if (ownTerrainNumber == 6)
                                            {
                                                // { Original unreachable branch retained: the outer condition excludes terrain 0. }
                                                if (neighbourTerrainNumber == 0)
                                                {
                                                    Transitions[side] = (byte)(side + 96);
                                                }
                                                else
                                                {
                                                    Transitions[side] = (byte)((byte)(neighbourTerrainNumber << 4) + 3 + side);
                                                    isShifted = true;
                                                }
                                            }
                                            else
                                            {
                                                if (ownTerrainNumber == 0)
                                                {
                                                    Transitions[side] = (byte)(side + 3);
                                                    isShifted = true;
                                                }
                                                else
                                                {
                                                    int random = PresentationRandom.Draw(3);
                                                    Transitions[side] = (byte)((random * 3) + (byte)(ownTerrainNumber << 4) + side + 6);
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        if (Transitions[side] != NoTransition)
        {
            // A library file that is not there links no library, and the side has no transition then.
            if (GetResource<HexagonResource>().TransitionLibrary?.GetSafe(Transitions[side]) is not null)
            {
                TransitionSides = (TransitionSides + (1 << side)).TruncateToByte();
                if (isShifted)
                {
                    TransitionSides = (TransitionSides + (1 << (side + 3))).TruncateToByte();
                }
            }
        }
    }

    private static ReadOnlySpan<byte> SideHexNumber => [6, 1, 2];
    private static ReadOnlySpan<byte> SideClear => [246, 237, 219];

    public new class Resource(CustomNode? owner) : HexagonResource(owner)
    {

        // AoWHex.pas:254. A hexagon of terrain 0 or 6 registers with no control, and neither do the
        // nodes below it.
        public override NodeWalk RegisterWithControlsBeforeChildren()
            => IsUnregisteredTerrain() ? NodeWalk.StopBelow : base.RegisterWithControlsBeforeChildren();

        // AoWHex.pas:254
        public override void RegisterWithControlsAfterChildren()
        {
            if (!IsUnregisteredTerrain())
            {
                base.RegisterWithControlsAfterChildren();
            }
        }

        private bool IsUnregisteredTerrain()
        {
            int terrainNumber = TerrainList.Terrain[0].ToOriginal();
            return (byte)terrainNumber is 0 or 6;
        }
    }
}
