// Translated from CityWall.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;
using Aow.Game.Draw;

using Aow.Game.Magic.Abilities;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;

namespace Aow.Game.World.Terrain;

public class CityWallDoor(CustomNode? owner) : CityWall(owner)
{

    // CityWall.pas:381
    public new const int ClassId = CombatStructure.ClassId;

    // CityWall.pas:428
    public override FootprintCell<OverlayType> GetOverlay(int index) => FootprintCell<OverlayType>.Keep;

    // CityWall.pas:431
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        CombatMap statusCombatMap = Engine.CombatMap;
        if (statusCombatMap.Status.Contains(HexSpriteMapStatuses.Editting) || statusCombatMap.CombatOrNull is null)
        {
            base.Show(pixelXSurface, pixelYSurface, lockedSurface);
        }
        else
        {
            int hexY = HexY;
            int hexX = HexX;
            CombatMap doorCombatMap = Engine.CombatMap;
            TacticalBattleUnitHexSprite? unitHexSprite = doorCombatMap.MapContainer[0].GetField(hexX, hexY).FindOwnedChild<TacticalBattleUnitHexSprite>(TacticalBattleUnitHexSprite.ClassId);
            if (unitHexSprite is not null)
            {
                if (unitHexSprite.Unit.Side != CombatSideIndex.Defender)
                {
                    unitHexSprite = null;
                }
            }

            bool isOpen = HitPoints == 0;
            if (!isOpen)
            {
                CombatPlayerId combatPlayerIndex = doorCombatMap.Combat.CombatData.Players.IndexOfPlayer(doorCombatMap.CurrentPlayer)!.Value;
                isOpen = Engine.CombatMap.Combat.CombatData.Players.GetPlayers(combatPlayerIndex).SideIndex != 1 && unitHexSprite is null;
            }

            if (isOpen)
            {
                base.Show(pixelXSurface, pixelYSurface, lockedSurface);
            }
        }
    }

    // CityWall.pas:384
    public override HexSpriteMoveOnResult CanMoveOn(in HexSpriteMoveOnInfo info, HexSpriteMoveOnResult moveResult)
    {
        if (info.HexNumber == 0)
        {
            int cost = HitPoints == 0
                ? ((MoveControl)info.Sender).MovePointTable.CostOf(info.MapField.TerrainNumber, overlayIndex: (int)OverlayType.Rubble - MovementTables.FirstOverlay)
                : ((CombatMoveControl)info.Sender).MoveFlags.Contains(CombatMoveModes.Wall)
                    ? WallWalkCost
                    : ((CombatMoveControl)info.Sender).MoveFlags.Contains(CombatMoveModes.WallCrushing) && HexX == ((MoveControl)info.Sender).Destination.X && HexY == ((MoveControl)info.Sender).Destination.Y
                        ? 0
                        : ((CombatMoveControl)info.Sender).UnitHexSprite.Unit.GetAbilityEnabled(AbilityId.Flying) || ((CombatMoveControl)info.Sender).UnitHexSprite.Unit.GetAbilityEnabled(AbilityId.PassWall) || ((CombatMoveControl)info.Sender).UnitHexSprite.Unit.Side == CombatSideIndex.Defender
                            ? ((MoveControl)info.Sender).MovePointTable.CostOf(info.MapField.TerrainNumber, overlayIndex: OverlayType.StoredNone - MovementTables.FirstOverlay)
                            : ((CombatMoveControl)info.Sender).UnitHexSprite.Unit.GetAbilityEnabled(AbilityId.Floating)
                                ? -1
                                : ((MoveControl)info.Sender).MovePointTable.CostOf(info.MapField.TerrainNumber, overlayIndex: (int)OverlayType.Obstacle - MovementTables.FirstOverlay);

            return new HexSpriteMoveOnResult(cost, Done: true);
        }

        return moveResult;
    }

    // CityWall.pas:409
    // A negative terrain number does not reach this check in play: every shipped tactical map covers
    // wall hexes with hexagons, ClearTerrain keeps hexagons, RandomMap skips negative samples, and
    // CanMoveOn rejects a blank field except for WallCrushing at its destination. In Delphi
    // FMovePointTable[-1, 8] reads byte 1 of FProcessedCount in front of the table.
    public override int CanMoveOver(in HexSpriteSenderInfo info)
    {
        return info.HexNumber == 0
            ? HitPoints == 0 || ((CombatMoveControl)info.Sender).UnitHexSprite.Unit.Side == CombatSideIndex.Defender || ((CombatMoveControl)info.Sender).UnitHexSprite.Unit.GetAbilityEnabled(AbilityId.PassWall) || ((CombatMoveControl)info.Sender).UnitHexSprite.Unit.GetAbilityEnabled(AbilityId.WallClimbing) || ((CombatMoveControl)info.Sender).MoveFlags.Contains(CombatMoveModes.Climbing) || ((CombatMoveControl)info.Sender).MoveFlags.Contains(CombatMoveModes.Wall)
                ? 1
                : ((CombatMoveControl)info.Sender).UnitHexSprite.Unit.GetAbilityEnabled(AbilityId.Floating)
                    ? 0
                    : info.MapField.TryGetTerrain() is null
                        ? 0
                        : ((MoveControl)info.Sender).MovePointTable.CostOf(info.MapField.TerrainNumber, overlayIndex: (int)OverlayType.Obstacle - MovementTables.FirstOverlay) != 0 ? 1 : 0
            : 1;
    }

    public new class Resource(CustomNode? owner) : CityWall.Resource(owner)
    {

        // CityWall.pas:451
        public new const int ClassId = 2_229_511;

        // CityWall.pas:457
        public override int ResourceUserClassId() => CombatStructure.ClassId;

        // CityWall.pas:454
        public override string ResourceEditName() => "Combat City Door";

    }
}
