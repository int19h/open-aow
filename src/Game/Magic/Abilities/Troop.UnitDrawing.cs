using Aow.Engine.Collections;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;

using Aow.Game.Host;

using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.Magic.Abilities;

public partial class Troop
{
    public virtual int Show(int x, int y, in LockedSurface lockedSurface, in UnitShowInfo info)
    {
        int result = 0;
        int resourceIndex = UnitGraphicsResourceIndex;
        if (info.Animation != UnitAnimation.None)
        {
            GamePack gamePack = Engine.GamePack;
            ImageSequence? sequence = gamePack.UnitGraphicsResources[resourceIndex].Sequences.ItemOrNull(((int)info.Animation * UnitGraphicsResource.DirectionsPerAnimation) + info.Direction - 1);
            if (sequence is not null)
            {
                int frame;
                if (!info.Looped)
                {
                    int totalFrames = sequence.TotalSequenceFrames;
                    frame = sequence.GetUnloopedFrameIndex(info.Frame);
                    if (frame >= 0)
                    {
                        ImageDraw.Required(sequence.ImageLibrary, index: frame).Show(x + sequence.OffsetX + 16, y + sequence.OffsetY + 20, lockedSurface);
                    }
                    else
                    {
                        gamePack.UnitGraphicsResources[resourceIndex].Show(info.Direction, x + sequence.OffsetX + 16, y + sequence.OffsetY + 20, lockedSurface);
                    }

                    if (totalFrames - info.Frame > result)
                    {
                        result = totalFrames - info.Frame;
                    }
                }
                else
                {
                    frame = sequence.GetFrameIndex(info.Frame, offset: FrameFixtureInputs.AnimationOffset(this));
                    if (frame >= 0)
                    {
                        ImageDraw.Required(sequence.ImageLibrary, index: frame).Show(x + sequence.OffsetX + 16, y + sequence.OffsetY + 20, lockedSurface);
                    }

                    result = 1;
                }

                sequence = sequence.Next;
                while (sequence is not null)
                {
                    frame = sequence.GetFrameIndex(info.Frame, offset: 0);
                    if (frame >= 0)
                    {
                        ImageDraw.Required(sequence.ImageLibrary, index: frame).Show(x + sequence.OffsetX + 16, y + sequence.OffsetY + 20, lockedSurface);
                    }

                    sequence = sequence.Next;
                }
            }
            else
            {
                result = -1;
            }
        }
        else
        {
            result = -1;
        }

        if (GetAbilityEnabled(AbilityId.Poisoned))
        {
            if (info.Looped)
            {
                Engine.GamePack.AbilityControl[AbilityId.Poisoned].ImageSequences.ShowLooped(0, x + 32, y + 32, Engine.StrategicMap.Frame, lockedSurface);
            }
            else
            {
                _ = Engine.GamePack.AbilityControl[AbilityId.Poisoned].ImageSequences.Show(0, x + 32, y + 32, frame: 4, lockedSurface);
            }
        }

        if (GetAbilityEnabled(AbilityId.Vertigo))
        {
            if (info.Looped)
            {
                Engine.GamePack.AbilityControl[AbilityId.Vertigo].ImageSequences.ShowLooped(0, x + 32, y + 32, Engine.StrategicMap.Frame, lockedSurface);
            }
            else
            {
                _ = Engine.GamePack.AbilityControl[AbilityId.Vertigo].ImageSequences.Show(0, x + 32, y + 32, frame: 4, lockedSurface);
            }
        }

        if (GetAbilityEnabled(AbilityId.Cursed))
        {
            if (info.Looped)
            {
                Engine.GamePack.AbilityControl[AbilityId.Cursed].ImageSequences.ShowLooped(0, x + 32, y + 32, Engine.StrategicMap.Frame, lockedSurface);
            }
            else
            {
                _ = Engine.GamePack.AbilityControl[AbilityId.Cursed].ImageSequences.Show(0, x + 32, y + 32, frame: 4, lockedSurface);
            }
        }

        if (info.Overlays.Contains(UnitOverlayModes.HitPoints))
        {
            int hitPointsToHitPercent = HitChance.HitPointsToHitPercent(hits: Hits, hitPoints: GetHitPoints()).TruncateToByte();
            HitChance.ShowHitPercent(x, y, surface: lockedSurface, percent: hitPointsToHitPercent, engine: Engine);
        }

        if (info.Overlays.Contains(UnitOverlayModes.Combat))
        {
            if (GetHitPoints() == 0)
            {
                ImageDraw.Required(Engine.GamePack.CombatImages, index: 4).Show(x + 18, y + 10, lockedSurface);
            }

            if (GetAbilityEnabled(AbilityId.Seduced))
            {
                Engine.GamePack.AbilityControl[AbilityId.Seduced].ImageSequences.ShowLooped(0, x + 32, y + 40, Engine.StrategicMap.Frame, lockedSurface);
            }

            if (GetAbilityEnabled(AbilityId.Dominated))
            {
                Engine.GamePack.AbilityControl[AbilityId.Dominated].ImageSequences.ShowLooped(0, x + 32, y + 40, Engine.StrategicMap.Frame, lockedSurface);
            }

            if (GetAbilityEnabled(AbilityId.Charmed))
            {
                Engine.GamePack.AbilityControl[AbilityId.Charmed].ImageSequences.ShowLooped(0, x + 32, y + 40, Engine.StrategicMap.Frame, lockedSurface);
            }

            if (GetAbilityEnabled(AbilityId.Webbed))
            {
                Engine.GamePack.AbilityControl[AbilityId.Webbed].ImageSequences.ShowLooped(0, x + 32, y + 40, Engine.StrategicMap.Frame, lockedSurface);
            }

            if (GetAbilityEnabled(AbilityId.Stunned))
            {
                Engine.GamePack.AbilityControl[AbilityId.Stunned].ImageSequences.ShowLooped(0, x + 32, y + 35, Engine.StrategicMap.Frame, lockedSurface);
            }

            if (GetAbilityEnabled(AbilityId.Frozen))
            {
                Engine.GamePack.AbilityControl[AbilityId.Frozen].ImageSequences.ShowLooped(0, x + 32, y + 32, Engine.StrategicMap.Frame, lockedSurface);
            }

            if (GetAbilityEnabled(AbilityId.Entangled))
            {
                Engine.GamePack.AbilityControl[AbilityId.Entangled].ImageSequences.ShowLooped(0, x + 32, y + 35, Engine.StrategicMap.Frame, lockedSurface);
            }

            if (GetAbilityEnabled(AbilityId.Burning))
            {
                Engine.GamePack.AbilityControl[AbilityId.Burning].ImageSequences.ShowLooped(0, x + 32, y + 35, Engine.StrategicMap.Frame, lockedSurface);
            }

            if (GetAbilityEnabled(AbilityId.Possessed))
            {
                Engine.GamePack.AbilityControl[AbilityId.Possessed].ImageSequences.ShowLooped(0, x + 32, y + 40, Engine.StrategicMap.Frame, lockedSurface);
            }

            if (GetAbilityEnabled(AbilityId.TurnedUndead))
            {
                Engine.GamePack.AbilityControl[AbilityId.TurnedUndead].ImageSequences.ShowLooped(0, x + 32, y + 40, Engine.StrategicMap.Frame, lockedSurface);
            }
        }

        if (UnitStatus.Contains(UnitStatuses.Enchanted))
        {
            if (info.Looped)
            {
                Engine.GamePack.ImageSequences.ShowLooped(70, x + 32, y + 40, Engine.StrategicMap.Frame, lockedSurface);
            }
            else
            {
                _ = Engine.GamePack.ImageSequences.Show(70, x + 32, y + 40, frame: 5, lockedSurface);
            }
        }

        return result;
    }
}
