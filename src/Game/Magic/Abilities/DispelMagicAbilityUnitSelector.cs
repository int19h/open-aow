// Translated from AoWE.pas.
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Game.Commands;
using Aow.Game.Net;
using Aow.Game.Session;
using Aow.Game.Units;

namespace Aow.Game.Magic.Abilities;

public sealed class DispelMagicAbilityUnitSelector(EngineObject creator) : UnitSelector(creator)
{

    // AoWAb.PAS:4403
    public override bool CanSelectUnit(Troop troop) => troop.CanDispelEnchantment(Player);

    // AoWAb.PAS:4407
    public override bool Select()
    {
        // Another player's event can end the caster while the window is open (deviations.md section 141).
        if (SourceUnit is { IsInPlay: true } source && CanSelect().IsAllowed && !Creator.Engine.StrategicMap.Players[source.Player].IsBusy)
        {
            int unitIndex = 0;
            Troop? target = null;
            while (target is null && unitIndex != Units.Count)
            {
                if ((Selection & (1 << unitIndex)) != 0)
                {
                    target = Units.ItemOrNull(unitIndex);
                }

                unitIndex += 1;
            }

            if (target is not null)
            {
                DispelMagicAbilityTokenEvent tokenEvent = new(null)
                {
                    Holder = Creator.CreationHolder(),
                    SourceId = source.UnitId,
                    SourcePlayer = PlayerId.FromOriginal((byte)PlayerIdExtensions.ToOriginal(source.Player)),
                    TargetId = target.UnitId,
                    TargetPlayer = PlayerId.FromOriginal((byte)PlayerIdExtensions.ToOriginal(target.Player)),
                };
                TokenControl tokenControl = Creator.Engine.StrategicMap.TokenManager.GetTokenControl(source.Player);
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
