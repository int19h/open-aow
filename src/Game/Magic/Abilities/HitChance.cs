
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.World.Map;
using Aow.Rtl;
namespace Aow.Game.Magic.Abilities;

internal static class HitChance
{
    // Combat.pas:1799. Each point of attack over defense is ten chance points from an even chance.
    // The floor and the ceiling are different tens from that step. A dispel uses the same digits in another formula.
    private const int HitChancePerPoint = 10;
    private const int EvenHitChance = 50;
    private const int HitChanceMinimum = 10;
    private const int HitChanceMaximum = 90;

    // PlayerC.PAS:2007. A full bar, a full roll and a chance written as a fraction share this scale.
    private const int HitPercentBase = 100;

    // PlayerC.PAS:2021. The bar draws this many percent in one pixel. The picture offsets stay numbers.
    private const int HitBarPercentPerPixel = 4;

    internal static bool HitRole(int attackDefense, GameEngine engine)
    {
        attackDefense = (attackDefense * HitChancePerPoint) + EvenHitChance;
        if (attackDefense < HitChanceMinimum)
        {
            attackDefense = HitChanceMinimum;
        }

        if (attackDefense > HitChanceMaximum)
        {
            attackDefense = HitChanceMaximum;
        }

        return engine.Random.Next(HitPercentBase) < attackDefense;
    }

    internal static float HitRoleProbability(int attackDefense)
    {
        int chance = (attackDefense * HitChancePerPoint) + EvenHitChance;
        if (chance < HitChanceMinimum)
        {
            chance = HitChanceMinimum;
        }

        if (chance > HitChanceMaximum)
        {
            chance = HitChanceMaximum;
        }

        return (float)((double)chance / HitPercentBase);
    }

    internal static int HitPointsToHitPercent(int hitPoints, int hits)
    {
        int result = hitPoints * HitPercentBase / hits;
        if (result == 0 && hitPoints != 0)
        {
            result = 1;
        }

        return result > HitPercentBase ? HitPercentBase : result;
    }

    internal static void ShowHitPercent(int x, int y, in LockedSurface surface, int percent, GameEngine engine)
    {
        LockedSurface lockedSurface;
        lockedSurface = surface;
        GamePack gamePack = engine.GamePack;
        ImageDraw.Required(gamePack.CombatImages, index: 0).Show(x + 20, y + 54, lockedSurface);
        Rect clipRectangle = lockedSurface.ClipRectangle;
        clipRectangle.Right = x + 20 + ((percent + (HitBarPercentPerPixel - 1)) / HitBarPercentPerPixel);
        lockedSurface.ClipRectangle = clipRectangle;
        if (lockedSurface.ClipRectangle.Right > surface.ClipRectangle.Right)
        {
            Rect clipRectangle2 = lockedSurface.ClipRectangle;
            clipRectangle2.Right = surface.ClipRectangle.Right;
            lockedSurface.ClipRectangle = clipRectangle2;
        }
        ImageDraw.Required(gamePack.CombatImages, index: 1).Show(x + 20, y + 54, lockedSurface);
    }
}
