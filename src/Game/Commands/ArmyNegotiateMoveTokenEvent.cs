// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Game.Draw;

using Aow.Game.Events;

using Aow.Game.Session;
using Aow.Game.Units;

using Aow.Game.World.Map;
using Aow.Game.World.Movement;

using Aow.Rtl;

namespace Aow.Game.Commands;

public class ArmyNegotiateMoveTokenEvent(CustomNode? owner) : MoveArmyTokenEvent(owner)
{
    public new const int ClassId = 135_430;

    // MoveT.PAS:2400
    public override bool Validate()
    {
        // { Matches: Assign inherited Validate to Result before the conjunction. }
        bool result = base.Validate();
        return result && Engine.StrategicMap.MapContainer.GetField(Target.X, Target.Y, Target.MapLevel).GetMoveAction(ArmyHexSprite.Army.Player) == MoveAction.Negotiate;
    }

    // MoveT.PAS:2442
    public override bool Animating()
    {
        if (MoveIndex == 1)
        {
            if (ArmyHexSprite.GetMoveStatus() is { } status)
            {
                // { Process the negotiate or ordinary move animation. }
                // { Evaluate the map field directly. }
                return GetMapField(Path[0].Location).GetMoveAction(ArmyHexSprite.Army.Player) == MoveAction.Negotiate
                    ? status < 50
                    : status < 100;
            }
            else
            {
                return false;
            }
        }
        else
        {
            return base.Animating();
        }
    }

    // MoveT.PAS:2407
    public override bool CanMoveNext()
    {
        if (MoveIndex == 1)
        {
            // { Evaluate the map field directly. }
            return GetMapField(Path[0].Location).GetMoveAction(ArmyHexSprite.Army.Player) == MoveAction.Negotiate || base.CanMoveNext();
        }
        else
        {
            // { Otherwise retain the successful negotiation test. }
            return base.CanMoveNext();
        }
    }

    // MoveT.PAS:2419
    public override MoveStatus ExecuteMove()
    {
        if (MoveIndex == 1)
        {
            MapField field = GetMapField(Path[0].Location);
            if (field.GetMoveAction(ArmyHexSprite.Army.Player) == MoveAction.Negotiate)
            {
                int direction = GetDirection(1);
                if (direction == 0)
                {
                    direction = GetHexDirection(1);
                }

                if (direction is > 0 and <= HexGeometry.NeighborCount)
                {
                    ArmyHexSprite.SetDirection(direction.TruncateToByte());
                }
                else
                {
                    ArmyHexSprite.SetDirection(0);
                }

                PathStep stepForX = Path[0];
                PathStep stepForY = Path[0];
                PathStep stepForLevel = Path[0];
                PathStep stepForCost = Path[0];
                NegotiateArmy(ArmyHexSprite.Army.Player, ArmyHexSprite, units: SelectedUnits, stepForX.Location.X, stepForY.Location.Y, mapLevel: stepForLevel.Location.MapLevel, movePoints: stepForCost.MoveCost);
                return MoveStatus.Done;
            }
            else
            {
                return base.ExecuteMove();
            }
        }
        else
        {
            return base.ExecuteMove();
        }
    }

    internal static void NegotiateArmy(PlayerId? player, ArmyHexSprite armyHexSprite, TroopSelection units, int x, int y, int mapLevel, int movePoints)
    {
        StrategicMap strategicMap = armyHexSprite.Engine.StrategicMap;
        if (strategicMap.Players[player].PlayerType == PlayerType.Human)
        {
            if (player == strategicMap.SeatedPlayer)
            {
                NegotiateRequestEventLog negotiateRequestEventLog = new(null, holder: armyHexSprite)
                {
                    ArmyId = armyHexSprite.Army.CreateId(units),
                    MovePoints = movePoints,
                    Hex = new MapCoordinate(unchecked((sbyte)(byte)x), unchecked((sbyte)(byte)y), unchecked((sbyte)(byte)mapLevel)),
                    Player = PlayerId.FromOriginal((sbyte)(byte)PlayerIdExtensions.ToOriginal(player)),
                };
                bool isAccepted = strategicMap.MapContainer.GetField(x, y, mapLevel).Fold<INegotiationParty, bool>(
                    false,
                    fold: (isAnyAccepted, party, visit) => party.IncomingNegotiateRequest(negotiateRequestEventLog, visit: visit) || isAnyAccepted);
                if (isAccepted)
                {
                    _ = negotiateRequestEventLog.Execute(isImmediate: true, trigger: ExecuteTrigger.Event, done: null);
                }
            }
        }
        else if (armyHexSprite.Engine.StrategicMap.Players[player].IsLocal)
        {
            NegotiateRequestEventLog negotiateRequestEventLog = new(null, holder: armyHexSprite)
            {
                ArmyId = armyHexSprite.Army.CreateId(units),
                MovePoints = movePoints,
                Hex = new MapCoordinate(unchecked((sbyte)(byte)x), unchecked((sbyte)(byte)y), unchecked((sbyte)(byte)mapLevel)),
                Player = PlayerId.FromOriginal((sbyte)(byte)PlayerIdExtensions.ToOriginal(player)),
            };
            bool isAccepted = armyHexSprite.Engine.StrategicMap.MapContainer.GetField(x, y, mapLevel).Fold<INegotiationParty, bool>(
                false,
                fold: (isAnyAccepted, party, visit) => party.IncomingNegotiateRequest(negotiateRequestEventLog, visit: visit) || isAnyAccepted);
            _ = isAccepted && armyHexSprite.Engine.StrategicMap.Players[player].Gems >= negotiateRequestEventLog.Gold
                ? negotiateRequestEventLog.Accept()
                : negotiateRequestEventLog.Reject();
        }
    }
}
