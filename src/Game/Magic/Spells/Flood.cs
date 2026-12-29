// Translated from GlobalEnchantmentSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Commands;

using Aow.Game.Draw.Animations;

using Aow.Game.Magic.Abilities;

using Aow.Game.World.Map;

namespace Aow.Game.Magic.Spells;

public class Flood : GlobalEnchantmentSpell
{
    // GlobalEnchantmentSpells.pas:1356
    public Flood(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.Flood)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: GameText.FloodText);
        SpellType = SpellType.Global;
        BaseManaCost = 1;
        SpellLevel = 4;
        MagicSphere = MagicSphere.Water;
    }

    // GlobalEnchantmentSpells.pas:1370
    public override bool ExecuteTokenEvent(SpellTokenEvent tokenEvent, Troop source, int executeCount)
    {
        _ = base.ExecuteTokenEvent(tokenEvent, source, executeCount);
        MapCoordinate location = source.Location;
        int x = location.X;
        int y = location.Y;
        int mapLevel = location.MapLevel;
        _ = Engine.StrategicMap.ValidateObservation(source.Player, x, y, mapLevel, radius: 0);
        TwinkleAnimation twinkle = new(null) { Holder = CreationHolder() };
        twinkle.Setup(Engine.GamePack.SpellControl[SpellId.Flood].CastImages.ImageSequences[0], mode: TwinkleModes.Rotate, count: 50, radius: 64, duration: 50, startDelay: 30);
        _ = Engine.StrategicMap.PlaceHex(twinkle, x, y, mapLevel: mapLevel);
        _ = CastSounds.Play(0);
        CastingDone(source, mana: tokenEvent.EventMana);
        return false;
    }

    // GlobalEnchantmentSpells.pas:1353
    public override GlobalEnchantment CreateEnchantment() => new FloodEnchantment(null, holder: CreationHolder());
}
