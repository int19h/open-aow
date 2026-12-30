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
        GetResource<HexagonResource>().Show(pixelX - pixelXSurface - HexGeometry.PixelOrigin, pixelY - pixelYSurface, lockedSurface, hex: this);
    }

    // Hexagon.pas:74
    public override void UpdateTransitions()
    {
        for (int sideOrdinal = 0; sideOrdinal < Transitions.Length; sideOrdinal++)
        {
            int side = sideOrdinal.TruncateToByte();
            UpdateTransition(side);
        }
    }

    // AoWHex.pas:119. At AoWHex.pas:123 of the original Keep and an empty notice are
    // both -1, so the body stays idle there. A notice with no terrain is not a replacement
    // candidate (issue 548, docs/specs/deviations.md section 56), so a value cell stays as it is.
    public override void ChangeTerrain(in HexSpriteTerrainInfo message)
    {
        if (message.HexNumber == 0 && message.TryGetTerrain() is { } terrain && GetTerrain(0).Value != terrain)
        {
            int classId = base.Resource.EngineClass.ClassId;
            MapObjectResource? replacement = Engine.GamePack.HexControl.GetRandomResource(terrainType: message.TryGetTerrain(), classId);
            if (replacement is not null)
            {
                SetResource(replacement);
                UpdateTransitions();
                Engine.StrategicMap.InvalidateStaticScene(Owner.HexX, Owner.HexY, Owner.HexLevel);
            }
            else
            {
                int hexLevel = HexLevel;
                int hexY = HexY;
                int hexX = HexX;
                _ = base.Resource.Engine.GamePack.HexControl.Place(Engine.StrategicMap.MapContainer, hexX, hexY, mapLevel: hexLevel, terrainType: message.TryGetTerrain());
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
                _ = base.Resource.Engine.GamePack.HexControl.Place(Engine.StrategicMap.MapContainer, hexX, hexY, mapLevel: hexLevel, terrainType: message.TryGetTerrain());
            }
            else
            {
                int hexLevel = HexLevel;
                int hexY = HexY;
                int hexX = HexX;
                _ = base.Resource.Engine.GamePack.HexControl.Place(Engine.StrategicMap.MapContainer, hexX, hexY, mapLevel: hexLevel, terrainType: TerrainType.Water);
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
        // Bits 0..2 mark a transition on that side and bits 3..5 mark the shifted picture.
        TransitionSides = (TransitionSides & ~((1 << side) | (1 << (side + 3)))).TruncateToByte();
        MapLevel mapLevel = Owner.Owner;
        (int neighbourHexX, int neighbourHexY) = HexGeometry.HexNumberToHex(SideHexNumber[side]);
        (neighbourHexX, neighbourHexY) = HexGeometry.TranslateHex(0, 0, Owner.HexX, Owner.HexY, neighbourHexX, neighbourHexY);
        if (neighbourHexX >= 0 && neighbourHexY >= 0 && mapLevel.Width > neighbourHexX && mapLevel.Height > neighbourHexY)
        {
            // A neighbour without a terrain yet reads -1, as in the original, so the test below skips it
            // while the map is set up (AoWHex.pas:150).
            int neighbourTerrainNumber = mapLevel.GetField(neighbourHexX, neighbourHexY).TerrainNumber;
            int ownTerrainNumber = GetTerrain(0).ToOriginal();
            if (ownTerrainNumber != neighbourTerrainNumber && ownTerrainNumber >= 0 && neighbourTerrainNumber is >= 0 and not (int)TerrainType.Rock and not (int)TerrainType.Earth and not (int)TerrainType.Border && ownTerrainNumber != (int)TerrainType.Border)
            {
                if (ownTerrainNumber == (int)TerrainType.Lava)
                {
                    if (neighbourTerrainNumber is (int)TerrainType.UndergroundWater or (int)TerrainType.UndergroundIce)
                    {
                        int random = PresentationRandom.Draw(3);
                        Transitions[side] = (byte)((random * 3) + side + 182);
                    }
                    else
                    {
                        if (neighbourTerrainNumber is not (int)TerrainType.Rock and not (int)TerrainType.Earth)
                        {
                            Transitions[side] = (byte)(side + 147);
                            isShifted = true;
                        }
                    }
                }
                else
                {
                    if (neighbourTerrainNumber == (int)TerrainType.Lava)
                    {
                        if (ownTerrainNumber is (int)TerrainType.UndergroundWater or (int)TerrainType.UndergroundIce)
                        {
                            int random = PresentationRandom.Draw(3);
                            Transitions[side] = (byte)((random * 3) + side + 182);
                        }
                        else
                        {
                            if (ownTerrainNumber is not (int)TerrainType.Rock and not (int)TerrainType.Earth)
                            {
                                Transitions[side] = (byte)(side + 144);
                            }
                        }
                    }
                    else
                    {
                        if (ownTerrainNumber == (int)TerrainType.UndergroundIce)
                        {
                            if (neighbourTerrainNumber == (int)TerrainType.UndergroundWater)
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
                            if (neighbourTerrainNumber == (int)TerrainType.UndergroundIce)
                            {
                                if (ownTerrainNumber == (int)TerrainType.UndergroundWater)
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
                                if (ownTerrainNumber == (int)TerrainType.UndergroundWater)
                                {
                                    Transitions[side] = (byte)(side + 163);
                                    isShifted = true;
                                }
                                else
                                {
                                    if (neighbourTerrainNumber == (int)TerrainType.UndergroundWater)
                                    {
                                        Transitions[side] = (byte)(side + 160);
                                    }
                                    else
                                    {
                                        if (neighbourTerrainNumber is not (int)TerrainType.Water and not (int)TerrainType.Ice)
                                        {
                                            if (ownTerrainNumber == (int)TerrainType.Ice)
                                            {
                                                // { Original unreachable branch retained: the outer condition excludes terrain 0. }
                                                if (neighbourTerrainNumber == (int)TerrainType.Water)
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
                                                if (ownTerrainNumber == (int)TerrainType.Water)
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

    // Directions 6, 1 and 2. A direction number, beside the 1 and the 2, not the count of neighbours.
    private static ReadOnlySpan<byte> SideHexNumber => [6, 1, 2];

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
