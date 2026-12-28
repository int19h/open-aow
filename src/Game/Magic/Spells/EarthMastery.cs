// Translated from GlobalEnchantmentSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Commands;
using Aow.Game.Draw;

using Aow.Game.Magic.Abilities;

using Aow.Game.World.Map;

namespace Aow.Game.Magic.Spells;

public class EarthMastery : GlobalEnchantmentSpell
{
    // GlobalEnchantmentSpells.pas:1877
    public EarthMastery(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.EarthMastery)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: GameText.EarthMasteryText);
        SpellType = SpellType.Global;
        BaseManaCost = 1;
        SpellLevel = 3;
        MagicSphere = MagicSphere.Earth;
        CastDuration = 40;
        AIBasePriority = 1_000;
    }

    // GlobalEnchantmentSpells.pas:1918
    public override bool ExecuteTokenEvent(SpellTokenEvent tokenEvent, Troop source, int executeCount)
    {
        _ = base.ExecuteTokenEvent(tokenEvent, source, executeCount);
        SpellTargets.NotifySpellSphere(source.Player, sphere: MagicSphere.Earth, engine: Engine);
        MapCoordinate location = source.Location;
        int x = location.X;
        int y = location.Y;
        int mapLevel = location.MapLevel;
        _ = Engine.StrategicMap.ValidateObservation(source.Player, x, y, mapLevel, radius: 0);
        _ = Engine.StrategicMap.AddEffect(WorldEffectType.EarthMastery);
        _ = CastSounds.Play(0);
        CastingDone(source, mana: tokenEvent.EventMana);
        return false;
    }

    // GlobalEnchantmentSpells.pas:1932
    public override GlobalEnchantment CreateEnchantment() => new EarthMasteryEnchantment(null, holder: CreationHolder());
}
