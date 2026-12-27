// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Game.Commands;
using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.Session;

namespace Aow.Game.Units;

public sealed class HealingUnitSelector(EngineObject creator) : UnitSelector(creator)
{

    // AoWAb.PAS:3894
    public override bool CanSelectUnit(Troop troop)
    {
        UnitType unitType = troop.GetUnitType();
        return unitType is UnitType.Humanoid or UnitType.Creature && troop.GetHits() != troop.GetHitPoints();
    }

    // AoWAb.PAS:3904
    public override bool Select()
    {
        // Another player's event can end the caster while the window is open (deviations.md section 141).
        Troop? source = Creator.GetEngine().StrategicMap.UnitControl.FindUnitInPlay(SourceUnitId);
        if (source is not null && CanSelect().IsAllowed && !Creator.GetEngine().StrategicMap.Players.GetPlayers(source.Player).GetBusy())
        {
            int unitIndex = 0;
            Troop? target = null;
            while (target is null && unitIndex != Units.GetCount())
            {
                if ((Selection & (1 << unitIndex)) != 0)
                {
                    target = Units.GetUnit(unitIndex);
                }

                unitIndex += 1;
            }

            if (target is not null)
            {
                HealingTokenEvent tokenEvent = new(null)
                {
                    Holder = Creator.CreationHolder(),
                    SourceId = source.UnitId,
                    SourcePlayer = PlayerId.FromOriginal((byte)PlayerIdExtensions.ToOriginal(source.Player)),
                    TargetId = target.UnitId,
                    TargetPlayer = PlayerId.FromOriginal((byte)PlayerIdExtensions.ToOriginal(target.Player)),
                };
                TokenControl tokenControl = Creator.GetEngine().StrategicMap.TokenManager.GetTokenControl(source.Player);
                tokenControl.AddEvent(tokenEvent);
                return true;
            }
            else
            {
                return false;
            }
        }
        else
        {
            return false;
        }
    }
}
