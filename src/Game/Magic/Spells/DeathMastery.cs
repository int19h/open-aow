// Translated from GlobalEnchantmentSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Draw.Animations;

using Aow.Game.Magic.Abilities;

using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.Magic.Spells;

public class DeathMastery : GlobalEnchantmentSpell
{
    // GlobalEnchantmentSpells.pas:1577
    public DeathMastery(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.DeathMastery)
    {
        SpellType = SpellType.Global;
        SpellName = AbilityRules.TranslateResourceString(Engine, text: GameText.DeathMasteryText);
        BaseManaCost = 1;
        SpellLevel = 4;
        // A default, as in the original. Release/Spells.pfs replaces it with Death when the game pack loads.
        MagicSphere = MagicSphere.Cosmos;
        CastDuration = 40;
        AIBasePriority = 1_000;
    }

    // GlobalEnchantmentSpells.pas:1618
    public override bool ExecuteTokenEvent(SpellTokenEvent tokenEvent, Troop source, int executeCount)
    {
        _ = base.ExecuteTokenEvent(tokenEvent, source, executeCount);
        SpellTargets.NotifySpellSphere(source.Player, sphere: MagicSphere.Death, engine: Engine);
        MapCoordinate location = source.Location;
        int x = location.X;
        int y = location.Y;
        int mapLevel = location.MapLevel;
        _ = Engine.StrategicMap.ValidateObservation(source.Player, x, y, mapLevel, radius: 0);
        StrategicMap strategicMap = Engine.StrategicMap;
        Animation animation = new(null, show: ShowAnimation)
        {
            Holder = CreationHolder(),
            AnimationLevel = 28
,
            AnimationMap = strategicMap,
            Tag = strategicMap.ViewWidth.TruncateToUInt16() | (strategicMap.ViewHeight << 16)
        };
        animation.Activate();

        _ = CastSounds.Play(0);
        CastingDone(source, mana: tokenEvent.EventMana);
        return false;
    }

    // GlobalEnchantmentSpells.pas:1590
    public override GlobalEnchantment CreateEnchantment() => new DeathMasteryEnchantment(null, holder: CreationHolder());

    // GlobalEnchantmentSpells.pas:1593
    public void ShowAnimation(Animation animation, int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        PresentationRandom.Seed = Engine.StrategicMap.Frame - animation.FrameCounter;
        int count = Engine.AnimationDetail switch
        {
            0 => 5,
            2 => 20,
            _ => 10,
        };
        for (int i = 0; i <= count - 1; i++)
        {
            int x = PresentationRandom.Draw(animation.Tag.TruncateToUInt16());
            int y = PresentationRandom.Draw((int)(uint)animation.Tag >>> 16);
            int speed = PresentationRandom.Draw(15) + 5;
            int image = PresentationRandom.Draw(3);
            // { Preserve the original image/displacement register lifetimes. }
            int displacement = (animation.FrameCounter - 45) * speed;
            x -= displacement * 2;
            y += displacement;
            _ = CastImages.Show(image, lockedSurface.ClipRectangle.Left + x, lockedSurface.ClipRectangle.Top + y, frame: 0, lockedSurface);
        }

        if (animation.FrameCounter == 90)
        {
            animation.Dispose();
        }
    }
}
