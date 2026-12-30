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

    public BattleEffectType BattleEffect
    {
        get
        {
            if (SpellKind is null && AbilityKind is null)
            {
                if (AbilityId == Magic.Abilities.AbilityId.SpellCasting && SpellIdExtensions.ToOriginal(SpellId) > Magic.Spells.SpellId.Values.AnimateDead)
                {
                    throw new IndexOutOfRangeException();
                }

                if (AbilityId != Magic.Abilities.AbilityId.SpellCasting && AbilityIdExtensions.ToOriginal(AbilityId) > Magic.Abilities.AbilityId.Values.DarkGift)
                {
                    throw new IndexOutOfRangeException();
                }
            }

            return SpellKind?.BattleEffect ?? AbilityKind?.BattleEffect ?? BattleEffectType.None;
        }
    }

    public RangedPathKind RangedPathKind => AbilityId == Magic.Abilities.AbilityId.SpellCasting && SpellIdExtensions.ToOriginal(SpellId) > Magic.Spells.SpellId.Values.AnimateDead
        ? throw new IndexOutOfRangeException()
        : SpellKind?.RangedPathKind ?? AbilityKind?.RangedPathKind ?? RangedPathKind.Arc50;

    public bool CanTargetWalls => SpellKind?.CanTargetWalls ?? AbilityKind?.CanTargetWalls ?? false;
    public RangedTargetMarker RangedTargetMarker => SpellKind?.RangedTargetMarker ?? RangedTargetMarker.Path;
    public bool ScaleCombatDamage => SpellKind?.ScaleCombatDamage ?? AbilityKind?.ScaleCombatDamage ?? true;
    public bool ScaleCombatHexDamage => SpellKind?.ScaleCombatHexDamage ?? true;
    public bool ReverseAllTargetDamage => SpellKind?.ReverseAllTargetDamage ?? false;
    public int? AICombatRange => SpellKind?.AICombatRange;
    public CombatTargetEvaluation CombatTargetEvaluation => SpellKind?.CombatTargetEvaluation ?? AbilityKind?.CombatTargetEvaluation ?? CombatTargetEvaluation.None;
    public int ScreenStrikeCount => SpellKind?.ScreenStrikeCount ?? 35;
    public int ScreenTargetHexCount => SpellKind?.ScreenTargetHexCount ?? 7;
    public ScreenTargetKind ScreenTargetKind => SpellKind?.ScreenTargetKind ?? ScreenTargetKind.Units;
    public RangedEventKind RangedEventKind => SpellKind?.RangedEventKind ?? RangedEventKind.Default;
    public RangedImpactKind RangedImpactKind => SpellKind?.RangedImpactKind ?? AbilityKind?.RangedImpactKind ?? RangedImpactKind.None;
    public RangedTargetMode RangedTargetMode => SpellKind?.RangedTargetMode ?? AbilityKind?.RangedTargetMode ?? RangedTargetMode.Keep;
    public int RangedFrameStep => SpellKind?.RangedFrameStep ?? AbilityKind?.RangedFrameStep ?? 1;
    public bool PlayEffectStartSound => SpellKind?.PlayEffectStartSound ?? AbilityKind?.PlayEffectStartSound ?? false;
    public bool PlayActionCastSound => SpellKind?.PlayActionCastSound ?? true;
    public BattleParticleStyle BattleParticleStyle => SpellKind?.BattleParticleStyle ?? BattleParticleStyle.Default;
    public bool IgnoreOwnDamage => AbilityKind?.IgnoreOwnDamage ?? false;
    public int AIValueWithoutMelee => AbilityKind?.AIValueWithoutMelee ?? 1;
    public TouchMoveKind TouchMoveKind => AbilityKind?.TouchMoveKind ?? TouchMoveKind.Default;
    public bool AllowsEmptyTouchTarget => AbilityKind?.AllowsEmptyTouchTarget ?? false;
    public bool PreventsFlee => AbilityKind?.PreventsFlee ?? false;
}
