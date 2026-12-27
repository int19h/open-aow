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
        SpellName = AbilityRules.TranslateResourceString(GetEngine(), text: GameText.EarthMasteryText);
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
        SpellTargets.NotifySpellSphere(source.Player, sphere: MagicSphere.Earth, engine: GetEngine());
        MapCoordinate location = source.GetLocation();
        int x = location.X;
        int y = location.Y;
        int mapLevel = location.MapLevel;
        _ = GetEngine().StrategicMap.ValidateObservation(source.Player, x, y, mapLevel, radius: 0);
        _ = GetEngine().StrategicMap.AddEffect(WorldEffectType.EarthMastery);
        _ = CastSounds.Play(0);
        CastingDone(source, mana: tokenEvent.EventMana);
        return false;
    }

    // GlobalEnchantmentSpells.pas:1932
    public override GlobalEnchantment CreateEnchantment() => new EarthMasteryEnchantment(null, holder: CreationHolder());
}
