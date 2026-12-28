// Translated from GlobalEnchantmentSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Commands;
using Aow.Game.Draw;

using Aow.Game.Magic.Abilities;

using Aow.Game.World.Map;

namespace Aow.Game.Magic.Spells;

public class SpellWard : GlobalEnchantmentSpell
{
    // GlobalEnchantmentSpells.pas:1949
    public SpellWard(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.SpellWard)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: GameText.SpellWardText);
        SpellType = SpellType.Global;
        BaseManaCost = 1;
        SpellLevel = 3;
        MagicSphere = MagicSphere.Earth;
    }

    // GlobalEnchantmentSpells.pas:1960
    public override bool ExecuteTokenEvent(SpellTokenEvent tokenEvent, Troop source, int executeCount)
    {
        _ = base.ExecuteTokenEvent(tokenEvent, source, executeCount);
        MapCoordinate location = source.Location;
        int x = location.X;
        int y = location.Y;
        int mapLevel = location.MapLevel;
        _ = Engine.StrategicMap.ValidateObservation(source.Player, x, y, mapLevel, radius: 0);
        _ = Engine.StrategicMap.AddEffect(WorldEffectType.SpellWard);
        _ = CastSounds.Play(0);
        CastingDone(source, mana: tokenEvent.EventMana);
        return false;
    }

    // GlobalEnchantmentSpells.pas:1973
    public override GlobalEnchantment CreateEnchantment() => new SpellWardEnchantment(null, holder: CreationHolder());
}
