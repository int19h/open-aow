// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;

using Aow.Game.Magic.Abilities;
using static Aow.Rtl.DelphiRounding;

namespace Aow.Game.Magic.Spells;

// inherited combat statistics, damage mode
public class Ooze : CombatSpell
{
    // CombatSpells.pas:1655. The damage value of a hit, and the cost recorded beside it.
    private const int OozeDamageValue = 200;

    public override BattleEffectType BattleEffect => BattleEffectType.ScreenNS;
    public override RangedPathKind RangedPathKind => RangedPathKind.TargetOnly;
    public override int ScreenStrikeCount => 19;
    public override ScreenTarget ScreenTarget => new(HexCount: 19, Kind: ScreenTargetKind.Terrain);
    public override RangedTargetMarker RangedTargetMarker => RangedTargetMarker.Ring19;
    public override RangedImpactKind RangedImpactKind => RangedImpactKind.Ooze;

    // CombatSpells.pas:1619
    public Ooze(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.Ooze)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: s_oozeText);
        CombatInfo = CombatInfo with
        {
            Attack = 0,
            Damage = 0,
            DamageTypes = DamageTypes.None,
            RepeatCount = 0,
            Range = 8
        };
    }

    // CombatSpells.pas:1635
    public override AbilityDamageValues GetCombatDamageValues(CombatObject source, CombatObject target)
    {
        _ = target.ProtectionTypes;
        _ = target.ImmunityTypes;
        int resistance = target.GetResistance();
        float hitRoleProbability = HitChance.HitRoleProbability(CombatInfo.Attack - resistance);
        return new AbilityDamageValues(
            SourceDamage: Round((double)hitRoleProbability * OozeDamageValue),
            SourceCost: OozeDamageValue,
            TargetDamage: 0,
            TargetCost: 0,
            DamageTypes: CombatInfo.DamageTypes);
    }

    private static readonly string s_oozeText = "Ooze";
}
