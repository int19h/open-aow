using Aow.Engine.Nodes;
using Aow.Game.Combat;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;

namespace Aow.Game.Tests;

[Collection("Engine")]
[EngineState]
public sealed class CombatKindViewTests
{
    private sealed class ModSpell(CustomNode? owner, EngineObject holder) : Spell(owner, holder: holder, spellId: SpellId.FromInt32(131))
    {
        public override RangedPathKind RangedPathKind => RangedPathKind.Arc20;
    }

    [Fact]
    public void EverySpellKeepsItsOldKindAnswers()
    {
        using GameEngine engine = Startup.CreateEngine(EngineFixture.PlayerInput);
        for (int id = 0; id <= SpellId.AnimateDead.Value; id++)
        {
            SpellId spellId = SpellId.FromInt32(id);
            Spell? spell = engine.GamePack.SpellControl.FindSpell(spellId);
            if (spell is not null)
            {
                CheckSpell(spell);
            }
            else
            {
                using Spell fallback = new(null, holder: engine, spellId: spellId);
                CheckSpell(fallback);
                Equal(ExpectedSpellEffect(id), actual: CombatKind.Resolve(AbilityId.SpellCasting, spell: spellId, engine: engine).BattleEffect, id: id, member: nameof(Spell.BattleEffect));
                Equal(ExpectedSpellPath(id), actual: CombatKind.Resolve(AbilityId.SpellCasting, spell: spellId, engine: engine).RangedPathKind, id: id, member: nameof(Spell.RangedPathKind));
                Equal(ExpectedSpellMarker(id), actual: CombatKind.Resolve(AbilityId.SpellCasting, spell: spellId, engine: engine).RangedTargetMarker, id: id, member: nameof(Spell.RangedTargetMarker));
            }
        }
    }

    [Fact]
    public void EveryAbilityKeepsItsOldKindAnswers()
    {
        using GameEngine engine = Startup.CreateEngine(EngineFixture.PlayerInput);
        for (int id = 0; id <= AbilityIdExtensions.LastOriginalAbility; id++)
        {
            AbilityId abilityId = AbilityId.FromInt32(id);
            Ability? ability = engine.GamePack.AbilityControl.FindAbility(abilityId);
            if (ability is not null)
            {
                CheckAbility(ability);
            }
            else
            {
                using Ability fallback = new(null, holder: engine, abilityId: abilityId);
                CheckAbility(fallback);
                Equal(ExpectedAbilityEffect(id), actual: CombatKind.Resolve(abilityId, spell: null, engine: engine).BattleEffect, id: id, member: nameof(Ability.BattleEffect));
                Equal(ExpectedAbilityPath(id), actual: CombatKind.Resolve(abilityId, spell: null, engine: engine).RangedPathKind, id: id, member: nameof(Ability.RangedPathKind));
                Equal(ExpectedAbilityTouchMove(id), actual: CombatKind.Resolve(abilityId, spell: null, engine: engine).TouchMoveKind, id: id, member: nameof(Ability.TouchMoveKind));
            }
        }
    }

    [Fact]
    public void RegisteredSpellPastTheOriginalTableAnswersItsOwnPath()
    {
        using GameEngine engine = Startup.CreateEngine(EngineFixture.PlayerInput);
        ModSpell spell = new(null, holder: engine);
        engine.GamePack.SpellControl.RegisterSpell(spell);

        Assert.Equal(RangedPathKind.Arc20, CombatKind.Resolve(AbilityId.SpellCasting, spell: spell.SpellId, engine: engine).RangedPathKind);
        Assert.Equal(BattleEffectType.None, CombatKind.Resolve(AbilityId.SpellCasting, spell: spell.SpellId, engine: engine).BattleEffect);
    }

    [Fact]
    public void NullAndUnregisteredIdsKeepTheirPathDefaultsAndFailures()
    {
        using GameEngine engine = Startup.CreateEngine(EngineFixture.PlayerInput);
        Equal(RangedPathKind.Arc50, actual: CombatKind.Resolve(AbilityId.SpellCasting, spell: null, engine: engine).RangedPathKind, id: 0, member: "null spell path");
        Equal(RangedPathKind.Arc50, actual: CombatKind.Resolve(ability: null, spell: null, engine: engine).RangedPathKind, id: -1, member: "null ability path");
        Equal(BattleEffectType.None, actual: CombatKind.Resolve(AbilityId.SpellCasting, spell: null, engine: engine).BattleEffect, id: 0, member: "null spell effect");
        Equal(BattleEffectType.None, actual: CombatKind.Resolve(ability: null, spell: null, engine: engine).BattleEffect, id: -1, member: "null ability effect");
        _ = Assert.Throws<IndexOutOfRangeException>(() => CombatKind.Resolve(AbilityId.SpellCasting, spell: SpellId.FromInt32(131), engine: engine).BattleEffect);
        _ = Assert.Throws<IndexOutOfRangeException>(() => CombatKind.Resolve(AbilityId.FromInt32(170), spell: null, engine: engine).BattleEffect);
        Equal(RangedTargetMarker.Path, actual: CombatKind.Resolve(AbilityId.SpellCasting, spell: null, engine: engine).RangedTargetMarker, id: 0, member: "null spell marker");
        Equal(TouchMoveKind.Default, actual: CombatKind.Resolve(ability: null, spell: null, engine: engine).TouchMoveKind, id: -1, member: "null ability touch move");
        Assert.False(CombatKind.Resolve(AbilityId.FromInt32(-1), spell: null, engine: engine).AllowsEmptyTouchTarget);
        Assert.False(CombatKind.Resolve(AbilityId.SpellCasting, spell: null, engine: engine).ShotHitsWalls);
    }

    private static void CheckSpell(Spell spell)
    {
        int id = spell.SpellId.Value;
        Equal(ExpectedSpellEffect(id), actual: spell.BattleEffect, id: id, member: nameof(Spell.BattleEffect));
        Equal(ExpectedSpellPath(id), actual: spell.RangedPathKind, id: id, member: nameof(Spell.RangedPathKind));
        Equal(id == SpellId.Values.Fireball, actual: spell.ShotHitsWalls, id: id, member: nameof(Spell.ShotHitsWalls));
        Equal(ExpectedSpellMarker(id), actual: spell.RangedTargetMarker, id: id, member: nameof(Spell.RangedTargetMarker));
        Equal(ExpectedSpellDamageScaling(id), actual: spell.ScaleCombatDamage, id: id, member: nameof(Spell.ScaleCombatDamage));
        Equal(id != SpellId.Values.MindDecay, actual: spell.ScaleCombatHexDamage, id: id, member: nameof(Spell.ScaleCombatHexDamage));
        Equal(id == SpellId.Values.HighPrayer, actual: spell.ReverseAllTargetDamage, id: id, member: nameof(Spell.ReverseAllTargetDamage));
        Equal(ExpectedSpellRange(id), actual: spell.AICombatRange, id: id, member: nameof(Spell.AICombatRange));
        Equal(ExpectedSpellTargetEvaluation(id), actual: spell.CombatTargetEvaluation, id: id, member: nameof(Spell.CombatTargetEvaluation));
        Equal(ExpectedSpellStrikeCount(id), actual: spell.ScreenStrikeCount, id: id, member: nameof(Spell.ScreenStrikeCount));
        Equal(id == SpellId.Values.Ooze ? new ScreenTarget(HexCount: 19, Kind: ScreenTargetKind.Terrain) : new ScreenTarget(HexCount: 7, Kind: ScreenTargetKind.Units), actual: spell.ScreenTarget, id: id, member: nameof(Spell.ScreenTarget));
        Equal(ExpectedSpellEvent(id), actual: spell.RangedEventKind, id: id, member: nameof(Spell.RangedEventKind));
        Equal(ExpectedSpellImpact(id), actual: spell.RangedImpactKind, id: id, member: nameof(Spell.RangedImpactKind));
        Equal(ExpectedSpellTargetMode(id), actual: spell.RangedTargetMode, id: id, member: nameof(Spell.RangedTargetMode));
        Equal(id == SpellId.Values.Fireball ? 2 : 1, actual: spell.RangedFrameStep, id: id, member: nameof(Spell.RangedFrameStep));
        Equal(id == SpellId.Values.Stoning, actual: spell.PlayEffectStartSound, id: id, member: nameof(Spell.PlayEffectStartSound));
        Equal(id is not (SpellId.Values.Tremors or SpellId.Values.Stoning or SpellId.Values.IceShards), actual: spell.PlayActionCastSound, id: id, member: nameof(Spell.PlayActionCastSound));
        Equal(ExpectedSpellParticles(id), actual: spell.BattleParticleStyle, id: id, member: nameof(Spell.BattleParticleStyle));
    }

    private static void CheckAbility(Ability ability)
    {
        int id = ability.AbilityId.Value;
        Equal(ExpectedAbilityEffect(id), actual: ability.BattleEffect, id: id, member: nameof(Ability.BattleEffect));
        Equal(ExpectedAbilityPath(id), actual: ability.RangedPathKind, id: id, member: nameof(Ability.RangedPathKind));
        Equal(id is AbilityId.Values.HurlBoulder or AbilityId.Values.FireCannon, actual: ability.ShotHitsWalls, id: id, member: nameof(Ability.ShotHitsWalls));
        Equal(ExpectedAbilityDamageScaling(id), actual: ability.ScaleCombatDamage, id: id, member: nameof(Ability.ScaleCombatDamage));
        Equal(id == AbilityId.Values.SelfDestruct, actual: ability.IgnoreOwnDamage, id: id, member: nameof(Ability.IgnoreOwnDamage));
        Equal(id == AbilityId.Values.WallCrushing ? 100 : 1, actual: ability.AIValueFactorWithoutMelee, id: id, member: nameof(Ability.AIValueFactorWithoutMelee));
        Equal(ExpectedAbilityTargetEvaluation(id), actual: ability.CombatTargetEvaluation, id: id, member: nameof(Ability.CombatTargetEvaluation));
        Equal(ExpectedAbilityImpact(id), actual: ability.RangedImpactKind, id: id, member: nameof(Ability.RangedImpactKind));
        Equal(id == AbilityId.Values.CallFlames ? RangedTargetMode.Clear : RangedTargetMode.Keep, actual: ability.RangedTargetMode, id: id, member: nameof(Ability.RangedTargetMode));
        Equal(ExpectedAbilityFrameStep(id), actual: ability.RangedFrameStep, id: id, member: nameof(Ability.RangedFrameStep));
        Equal(id == AbilityId.Values.SelfDestruct, actual: ability.PlayEffectStartSound, id: id, member: nameof(Ability.PlayEffectStartSound));
        Equal(ExpectedAbilityTouchMove(id), actual: ability.TouchMoveKind, id: id, member: nameof(Ability.TouchMoveKind));
        Equal(id is AbilityId.Values.SelfDestruct or AbilityId.Values.RoundAttack, actual: ability.AllowsEmptyTouchTarget, id: id, member: nameof(Ability.AllowsEmptyTouchTarget));
        Equal(ExpectedAbilityStrikeReach(id), actual: ability.StrikeReach, id: id, member: nameof(Ability.StrikeReach));
        Equal(id is AbilityId.Values.Flying or AbilityId.Values.WallClimbing or AbilityId.Values.PassWall or AbilityId.Values.WallCrushing, actual: ability.PreventsFlee, id: id, member: nameof(Ability.PreventsFlee));
    }

    internal static BattleEffectType ExpectedSpellEffect(int id) => id switch
    {
        SpellId.Values.DispelMagic or SpellId.Values.Haste or SpellId.Values.EnchantWeapon or SpellId.Values.StoneSkin or SpellId.Values.FreeMovement or SpellId.Values.Fury or SpellId.Values.Remedy or SpellId.Values.HolyChampion or SpellId.Values.UnholyChampion or SpellId.Values.Concealment or SpellId.Values.FireAura or SpellId.Values.Rejuvenate or SpellId.Values.WaterWalking or SpellId.Values.WindWalking or SpellId.Values.LiquidForm or SpellId.Values.HealingWater or SpellId.Values.Bless or SpellId.Values.DarkGift or SpellId.Values.TurnUndead or SpellId.Values.Slow or SpellId.Values.Entangle or SpellId.Values.CallFlames or SpellId.Values.Vaporize => BattleEffectType.Effect,
        SpellId.Values.SolarFlare or SpellId.Values.FlamingArrow => BattleEffectType.CometBall,
        SpellId.Values.HighPrayer => BattleEffectType.HighPrayer,
        SpellId.Values.DeathRay => BattleEffectType.Ray,
        SpellId.Values.DiseaseCloud => BattleEffectType.Cloud,
        SpellId.Values.Terror => BattleEffectType.ScreenNESW,
        SpellId.Values.MindDecay => BattleEffectType.MindDecay,
        SpellId.Values.ChainLightning => BattleEffectType.Chain,
        SpellId.Values.ColdBreath or SpellId.Values.FireBreath => BattleEffectType.Breath,
        SpellId.Values.Tremors => BattleEffectType.Tremors,
        SpellId.Values.Swarm => BattleEffectType.ScreenSwarm,
        SpellId.Values.GreatHail or SpellId.Values.Ooze => BattleEffectType.ScreenNS,
        SpellId.Values.Fireball or SpellId.Values.Stoning => BattleEffectType.Rock,
        SpellId.Values.Geyser => BattleEffectType.Geyser,
        SpellId.Values.IceShards => BattleEffectType.AltArrow,
        SpellId.Values.FrostBeam => BattleEffectType.FrostBeam,
        SpellId.Values.SacredWrath => BattleEffectType.SacredWrath,
        SpellId.Values.WindsOfFury => BattleEffectType.Winds,
        SpellId.Values.ShockWave => BattleEffectType.ShockWave,
        SpellId.Values.SacrificialFlame => BattleEffectType.SacFlame,
        SpellId.Values.RecallSpirits or SpellId.Values.AnimateDead => BattleEffectType.Resurrect,
        _ => BattleEffectType.None,
    };

    private static RangedPathKind ExpectedSpellPath(int id) => id switch
    {
        SpellId.Values.DeathRay => RangedPathKind.Straight25,
        SpellId.Values.ChainLightning => RangedPathKind.Straight25ClearObstacles,
        SpellId.Values.SolarFlare => RangedPathKind.Arc35,
        SpellId.Values.IceShards => RangedPathKind.Arc20,
        _ when ExpectedSpellEffect(id) is BattleEffectType.Breath or BattleEffectType.Effect or BattleEffectType.ScreenNS or BattleEffectType.ScreenSwarm or BattleEffectType.Geyser or BattleEffectType.Tremors or BattleEffectType.Cloud or BattleEffectType.Resurrect or BattleEffectType.FrostBeam or BattleEffectType.MindDecay or BattleEffectType.ShockWave or BattleEffectType.SacFlame or BattleEffectType.Winds => RangedPathKind.TargetOnly,
        _ => RangedPathKind.Arc50,
    };

    private static RangedTargetMarker ExpectedSpellMarker(int id) => id switch
    {
        SpellId.Values.Ooze or SpellId.Values.SacrificialFlame => RangedTargetMarker.Ring19,
        SpellId.Values.DiseaseCloud or SpellId.Values.MindDecay or SpellId.Values.GreatHail or SpellId.Values.Fireball or SpellId.Values.FrostBeam or SpellId.Values.RecallSpirits or SpellId.Values.AnimateDead => RangedTargetMarker.Ring7,
        _ => RangedTargetMarker.Path,
    };

    private static bool ExpectedSpellDamageScaling(int id) => id is not (SpellId.Values.DispelMagic or (>= SpellId.Values.Haste and <= SpellId.Values.StoneSkin) or SpellId.Values.FreeMovement or SpellId.Values.Fury or SpellId.Values.HolyChampion or SpellId.Values.UnholyChampion or SpellId.Values.FireAura or SpellId.Values.WaterWalking or SpellId.Values.WindWalking or SpellId.Values.LiquidForm or SpellId.Values.Bless or SpellId.Values.DarkGift or SpellId.Values.HighPrayer or SpellId.Values.MindDecay or SpellId.Values.Slow or SpellId.Values.Entangle);

    private static int? ExpectedSpellRange(int id) => id is SpellId.Values.ColdBreath or SpellId.Values.FireBreath ? 4 : null;

    private static CombatTargetEvaluation ExpectedSpellTargetEvaluation(int id) => id switch
    {
        SpellId.Values.Fireball => CombatTargetEvaluation.Fireball,
        SpellId.Values.ShockWave => CombatTargetEvaluation.ShockWave,
        SpellId.Values.SacrificialFlame => CombatTargetEvaluation.SacrificialFlame,
        SpellId.Values.SolarFlare or SpellId.Values.DeathRay or SpellId.Values.IceShards or SpellId.Values.Stoning or SpellId.Values.FlamingArrow => CombatTargetEvaluation.DirectPath,
        SpellId.Values.GreatHail => CombatTargetEvaluation.BestAreaWithWalls,
        SpellId.Values.DiseaseCloud or SpellId.Values.FrostBeam => CombatTargetEvaluation.BestArea,
        SpellId.Values.MindDecay => CombatTargetEvaluation.BestEnemyArea,
        SpellId.Values.Tremors => CombatTargetEvaluation.Tremors,
        SpellId.Values.SacredWrath => CombatTargetEvaluation.AllSides,
        SpellId.Values.HighPrayer => CombatTargetEvaluation.AllUnits,
        SpellId.Values.Terror => CombatTargetEvaluation.AllEnemies,
        SpellId.Values.ColdBreath or SpellId.Values.FireBreath => CombatTargetEvaluation.Breath,
        _ => CombatTargetEvaluation.None,
    };

    private static int ExpectedSpellStrikeCount(int id) => id switch
    {
        SpellId.Values.GreatHail => 21,
        SpellId.Values.Ooze => 19,
        _ => 35,
    };

    private static RangedEventKind ExpectedSpellEvent(int id) => id switch
    {
        SpellId.Values.Fireball => RangedEventKind.Fireball,
        SpellId.Values.ChainLightning => RangedEventKind.ChainLightning,
        SpellId.Values.Tremors => RangedEventKind.Tremors,
        SpellId.Values.AnimateDead or SpellId.Values.RecallSpirits => RangedEventKind.Resurrection,
        SpellId.Values.DiseaseCloud => RangedEventKind.DiseaseCloud,
        SpellId.Values.ShockWave => RangedEventKind.ShockWave,
        SpellId.Values.SacrificialFlame => RangedEventKind.SacrificialFlame,
        SpellId.Values.Terror => RangedEventKind.Terror,
        SpellId.Values.FrostBeam => RangedEventKind.FrostBeam,
        SpellId.Values.SacredWrath => RangedEventKind.SacredWrath,
        _ => RangedEventKind.Default,
    };

    private static RangedImpactKind ExpectedSpellImpact(int id) => id switch
    {
        SpellId.Values.ColdBreath or SpellId.Values.FireBreath => RangedImpactKind.Breath,
        SpellId.Values.GreatHail => RangedImpactKind.GreatHail,
        SpellId.Values.Ooze => RangedImpactKind.Ooze,
        SpellId.Values.CallFlames => RangedImpactKind.CallFlames,
        _ => RangedImpactKind.None,
    };

    private static RangedTargetMode ExpectedSpellTargetMode(int id) => id switch
    {
        SpellId.Values.DiseaseCloud or SpellId.Values.ChainLightning or SpellId.Values.CallFlames or SpellId.Values.GreatHail or SpellId.Values.Fireball or SpellId.Values.ShockWave or SpellId.Values.RecallSpirits or SpellId.Values.AnimateDead => RangedTargetMode.Clear,
        SpellId.Values.HighPrayer or SpellId.Values.MindDecay or SpellId.Values.FrostBeam or SpellId.Values.SacrificialFlame => RangedTargetMode.Caster,
        SpellId.Values.Swarm => RangedTargetMode.Swarm,
        SpellId.Values.SolarFlare => RangedTargetMode.SolarFlare,
        _ => RangedTargetMode.Keep,
    };

    private static BattleParticleStyle ExpectedSpellParticles(int id) => id switch
    {
        SpellId.Values.AnimateDead => BattleParticleStyle.Death,
        SpellId.Values.MindDecay => BattleParticleStyle.Decay,
        _ => BattleParticleStyle.Default,
    };

    internal static BattleEffectType ExpectedAbilityEffect(int id) => id switch
    {
        AbilityId.Values.Archery or AbilityId.Values.ShootJavelin or AbilityId.Values.ShootBlackJavelin or AbilityId.Values.PoisonDarts => BattleEffectType.Arrow,
        AbilityId.Values.HurlBoulder or AbilityId.Values.HurlStones or AbilityId.Values.FireCannon or AbilityId.Values.FireMusket => BattleEffectType.Rock,
        AbilityId.Values.Web or AbilityId.Values.Dominate or AbilityId.Values.Seduce or AbilityId.Values.InvokeDeath or AbilityId.Values.TurnUndead or AbilityId.Values.Entangle or AbilityId.Values.Healing or AbilityId.Values.DispelMagic or AbilityId.Values.SelfDestruct or AbilityId.Values.Possess or AbilityId.Values.Possessed or AbilityId.Values.RoundAttack or AbilityId.Values.WallCrushing or AbilityId.Values.Charm => BattleEffectType.Touch,
        AbilityId.Values.FlameThrowing or (>= AbilityId.Values.FireBreath and <= AbilityId.Values.GasBreath) => BattleEffectType.Breath,
        AbilityId.Values.CallFlames => BattleEffectType.Effect,
        AbilityId.Values.DoomGaze => BattleEffectType.Ray,
        AbilityId.Values.VenomousSpit or (>= AbilityId.Values.BlackBolts and <= AbilityId.Values.HolyBolts) => BattleEffectType.Comet,
        _ => BattleEffectType.None,
    };

    private static RangedPathKind ExpectedAbilityPath(int id) => id switch
    {
        AbilityId.Values.DoomGaze => RangedPathKind.Straight25,
        AbilityId.Values.Archery or AbilityId.Values.HurlBoulder or AbilityId.Values.HurlStones => RangedPathKind.Arc100,
        AbilityId.Values.FireCannon or AbilityId.Values.FireMusket or AbilityId.Values.ShootJavelin or AbilityId.Values.ShootBlackJavelin or AbilityId.Values.LightningBolts => RangedPathKind.Arc20,
        AbilityId.Values.FlameThrowing or AbilityId.Values.CallFlames or (>= AbilityId.Values.FireBreath and <= AbilityId.Values.GasBreath) => RangedPathKind.TargetOnly,
        _ => RangedPathKind.Arc50,
    };

    private static bool ExpectedAbilityDamageScaling(int id) => id is not ((>= AbilityId.Values.Web and <= AbilityId.Values.Seduce) or AbilityId.Values.Entangle or AbilityId.Values.DispelMagic or AbilityId.Values.Possess or AbilityId.Values.Possessed or AbilityId.Values.Charm);

    private static CombatTargetEvaluation ExpectedAbilityTargetEvaluation(int id) => id switch
    {
        AbilityId.Values.SelfDestruct => CombatTargetEvaluation.SelfDestructArea,
        AbilityId.Values.RoundAttack => CombatTargetEvaluation.RoundAttackArea,
        AbilityId.Values.Archery or AbilityId.Values.HurlStones or AbilityId.Values.FireMusket or AbilityId.Values.DoomGaze or AbilityId.Values.ShootJavelin or AbilityId.Values.ShootBlackJavelin or AbilityId.Values.PoisonDarts or AbilityId.Values.VenomousSpit or (>= AbilityId.Values.BlackBolts and <= AbilityId.Values.HolyBolts) => CombatTargetEvaluation.DirectPath,
        AbilityId.Values.HurlBoulder or AbilityId.Values.FireCannon => CombatTargetEvaluation.WallPath,
        AbilityId.Values.FlameThrowing or (>= AbilityId.Values.FireBreath and <= AbilityId.Values.GasBreath) => CombatTargetEvaluation.Breath,
        _ => CombatTargetEvaluation.None,
    };

    private static RangedImpactKind ExpectedAbilityImpact(int id) => id switch
    {
        AbilityId.Values.FlameThrowing or (>= AbilityId.Values.FireBreath and <= AbilityId.Values.GasBreath) => RangedImpactKind.Breath,
        AbilityId.Values.HurlBoulder => RangedImpactKind.HurlBoulder,
        AbilityId.Values.FireCannon => RangedImpactKind.FireCannon,
        AbilityId.Values.CallFlames => RangedImpactKind.CallFlames,
        _ => RangedImpactKind.None,
    };

    private static int ExpectedAbilityFrameStep(int id) => id is AbilityId.Values.FireCannon or AbilityId.Values.FireMusket or AbilityId.Values.ShootJavelin or AbilityId.Values.ShootBlackJavelin or AbilityId.Values.LightningBolts ? 2 : 1;

    private static TouchMoveKind ExpectedAbilityTouchMove(int id) => id switch
    {
        AbilityId.Values.SelfDestruct => TouchMoveKind.SelfDestruct,
        AbilityId.Values.RoundAttack => TouchMoveKind.RoundAttack,
        AbilityId.Values.WallCrushing => TouchMoveKind.WallCrushing,
        AbilityId.Values.Possess or AbilityId.Values.Possessed => TouchMoveKind.Possession,
        _ => TouchMoveKind.Default,
    };

    private static StrikeTargets ExpectedAbilityStrikeReach(int id) => id switch
    {
        AbilityId.Values.HurlBoulder or AbilityId.Values.FireCannon or AbilityId.Values.SelfDestruct => StrikeTargets.AllWalls | StrikeTargets.Structures | StrikeTargets.Terrain | (id == AbilityId.Values.SelfDestruct ? StrikeTargets.Units : StrikeTargets.None),
        AbilityId.Values.CallFlames => StrikeTargets.Units | StrikeTargets.WoodenWalls | StrikeTargets.Structures | StrikeTargets.Terrain,
        AbilityId.Values.FlameThrowing or AbilityId.Values.FireBreath => StrikeTargets.Units | StrikeTargets.Structures | StrikeTargets.Terrain,
        >= AbilityId.Values.ColdBreath and <= AbilityId.Values.GasBreath => StrikeTargets.Units,
        _ => StrikeTargets.None,
    };

    private static void Equal<T>(T expected, T actual, int id, string member)
        => Assert.True(EqualityComparer<T>.Default.Equals(expected, actual), userMessage: $"{id} {member}: expected {expected}, got {actual}");
}
