using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.World.Map;

namespace Aow.Game.Combat;

public readonly record struct CombatKind(AbilityId? AbilityId, SpellId? SpellId, Spell? SpellKind, Ability? AbilityKind)
{
    public static CombatKind Resolve(AbilityId? ability, SpellId? spell, GameEngine? engine)
    {
        GamePack? pack = engine?.GamePackOrNull;
        return ability == Magic.Abilities.AbilityId.SpellCasting
            ? new(AbilityId: ability, SpellId: spell, SpellKind: pack?.SpellControl.FindSpell(spell), AbilityKind: null)
            : new(AbilityId: ability, SpellId: spell, SpellKind: null, AbilityKind: ability is { Value: >= 0 } abilityId ? pack?.AbilityControl.FindAbility(abilityId) : null);
    }

    public BattleEffectType BattleEffect => SpellPastOriginalRange || AbilityPastOriginalRange
        ? throw new IndexOutOfRangeException()
        : SpellKind?.BattleEffect ?? AbilityKind?.BattleEffect ?? BattleEffectType.None;

    public RangedPathKind RangedPathKind => SpellPastOriginalRange
        ? throw new IndexOutOfRangeException()
        : SpellKind?.RangedPathKind ?? AbilityKind?.RangedPathKind ?? CombatKindDefaults.RangedPathKind;

    private bool SpellPastOriginalRange => SpellKind is null && AbilityId == Magic.Abilities.AbilityId.SpellCasting && SpellIdExtensions.ToOriginal(SpellId) > Magic.Spells.SpellId.Values.AnimateDead;

    private bool AbilityPastOriginalRange => AbilityKind is null && AbilityId != Magic.Abilities.AbilityId.SpellCasting && AbilityIdExtensions.ToOriginal(AbilityId) > Magic.Abilities.AbilityId.Values.DarkGift;

    public bool ShotHitsWalls => SpellKind?.ShotHitsWalls ?? AbilityKind?.ShotHitsWalls ?? false;
    public RangedTargetMarker RangedTargetMarker => SpellKind?.RangedTargetMarker ?? RangedTargetMarker.Path;
    public bool ScaleCombatDamage => SpellKind?.ScaleCombatDamage ?? AbilityKind?.ScaleCombatDamage ?? CombatKindDefaults.ScaleCombatDamage;
    public bool ScaleCombatHexDamage => SpellKind?.ScaleCombatHexDamage ?? CombatKindDefaults.ScaleCombatHexDamage;
    public bool ReverseAllTargetDamage => SpellKind?.ReverseAllTargetDamage ?? false;
    public int? AICombatRange => SpellKind?.AICombatRange;
    public CombatTargetEvaluation CombatTargetEvaluation => SpellKind?.CombatTargetEvaluation ?? AbilityKind?.CombatTargetEvaluation ?? CombatTargetEvaluation.None;
    public int ScreenStrikeCount => SpellKind?.ScreenStrikeCount ?? CombatKindDefaults.ScreenStrikeCount;
    public ScreenTarget ScreenTarget => SpellKind?.ScreenTarget ?? CombatKindDefaults.ScreenTarget;
    public RangedEventKind RangedEventKind => SpellKind?.RangedEventKind ?? RangedEventKind.Default;
    public RangedImpactKind RangedImpactKind => SpellKind?.RangedImpactKind ?? AbilityKind?.RangedImpactKind ?? RangedImpactKind.None;
    public RangedTargetMode RangedTargetMode => SpellKind?.RangedTargetMode ?? AbilityKind?.RangedTargetMode ?? RangedTargetMode.Keep;
    public int RangedFrameStep => SpellKind?.RangedFrameStep ?? AbilityKind?.RangedFrameStep ?? CombatKindDefaults.RangedFrameStep;
    public bool PlayEffectStartSound => SpellKind?.PlayEffectStartSound ?? AbilityKind?.PlayEffectStartSound ?? false;
    public bool PlayActionCastSound => SpellKind?.PlayActionCastSound ?? CombatKindDefaults.PlayActionCastSound;
    public BattleParticleStyle BattleParticleStyle => SpellKind?.BattleParticleStyle ?? BattleParticleStyle.Default;
    public bool IgnoreOwnDamage => AbilityKind?.IgnoreOwnDamage ?? false;
    public int AIValueFactorWithoutMelee => AbilityKind?.AIValueFactorWithoutMelee ?? CombatKindDefaults.AIValueFactorWithoutMelee;
    public TouchMoveKind TouchMoveKind => AbilityKind?.TouchMoveKind ?? TouchMoveKind.Default;
    public bool AllowsEmptyTouchTarget => AbilityKind?.AllowsEmptyTouchTarget ?? false;
    public bool PreventsFlee => AbilityKind?.PreventsFlee ?? false;
}
