using System.Globalization;
using System.Runtime.ExceptionServices;
using Aow.Game.Audio;
using Aow.Game.Combat;
using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Net;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Headless;

namespace Aow.Game.Tests;

/// <summary>
/// Combat spells the player casts go through SpellSweepPlayerInput. The input posts
/// CombatAbilityRangedTokenEvent, and the battle clock advances the effect until the token is done.
/// Random draws inside that token copy DefendersSeed. These facts sit beside the direct Execute
/// calls that stay, because those calls use a retired id or a null spell id no player can pick.
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class CombatSpellTokenPathTests
{
    // Seed 0 draws 0 from StrategicMap.Random, and the next HitRole roll is under every chance.
    private const int TokenSeed = 0;

    // A combat effect finishes well under the sweep's cap. Past this the token is stuck.
    private const int ClockCap = 8_000;

    // Spell Casting V pays 50. Twelve levels pay 120, which covers the combat spells these facts cast.
    private const int CastingLevel = 12;

    [Fact]
    public void TerrorThroughTheRangedTokenReseedsAndPanicsTheEnemy()
    {
        InBattle(body: (map, hero, defender) =>
        {
            Cast(map, hero: hero, spellId: SpellId.Terror);
            Assert.True(defender.GetAbilityEnabled(AbilityId.Panicked));
        });
    }

    [Fact]
    public void OozeThroughTheRangedTokenPlacesOozeOnOpenGround()
    {
        InBattle(body: (map, hero, _) =>
        {
            Cast(map, hero: hero, spellId: SpellId.Ooze);
            Assert.True(CountOoze(map) > 0);
        });
    }

    [Fact]
    public void DispelMagicThroughTheRangedTokenDrawsTheSynchronizedSeedAndChargesMana()
    {
        InBattle(body: (map, hero, defender) =>
        {
            StandBeside(map, source: hero, other: defender);
            Assert.True(defender.ExpandAbility(AbilityId.Haste));
            UnitEnchantment enchantment = defender.AbilityToEnchantment(AbilityId.Haste)!;
            enchantment.Source = PlayerIdExtensions.ToOriginal(defender.Player);
            Assert.True(defender.CanDispelEnchantment(hero.Player));
            Assert.True(defender.GetAbilityEnabled(AbilityId.Haste));

            Cast(map, hero: hero, spellId: SpellId.DispelMagic);

            Assert.False(defender.GetAbilityEnabled(AbilityId.Haste));
        });
    }

    [Fact]
    public void HighPrayerThroughTheRangedTokenBlessesAndHealsTheCaster()
    {
        InBattle(body: (map, hero, _) =>
        {
            TacticalBattleUnit caster = Find(map.Combat, troop: hero)!;
            Assert.False(hero.GetAbilityEnabled(AbilityId.HighPrayerBlessing));
            int wounded = Math.Max(1, caster.HitPoints - 5);
            caster.SetHitPoints(wounded);
            Cast(map, hero: hero, spellId: SpellId.HighPrayer);
            Assert.True(hero.GetAbilityEnabled(AbilityId.HighPrayerBlessing));
            Assert.True(caster.HitPoints > wounded);
        });
    }

    [Fact]
    public void EntangleThroughTheRangedTokenHoldsALivingEnemy()
    {
        InBattle(body: (map, hero, defender) =>
        {
            StandBeside(map, source: hero, other: defender);
            Assert.False(defender.GetAbilityEnabled(AbilityId.Flying));
            Assert.False(defender.GetAbilityEnabled(AbilityId.Entangled));
            Cast(map, hero: hero, spellId: SpellId.Entangle);
            Assert.True(defender.GetAbilityEnabled(AbilityId.Entangled));
        });
    }

    [Fact]
    public void MindDecayThroughTheRangedTokenDecaysALivingEnemy()
    {
        InBattle(body: (map, hero, defender) =>
        {
            StandBeside(map, source: hero, other: defender);
            Assert.False(defender.GetAbilityEnabled(AbilityId.Decay));
            Assert.False(defender.IsRetired);
            // The strike applies Decay while the effect is still running. Combat turns during the rest of
            // the effect retire a body that the damage kills, and CombatDone then removes the combat-long ability.
            bool landed = false;
            Cast(
                map,
                hero: hero,
                spellId: SpellId.MindDecay,
                watch: _ =>
                {
                    if (defender.GetAbilityEnabled(AbilityId.Decay))
                    {
                        landed = true;
                    }
                });
            Assert.True(landed);
            Assert.True(defender.GetAbilityEnabled(AbilityId.Decay) || defender.IsRetired);
        });
    }

    [Fact]
    public void BlessThroughTheRangedTokenEnchantsALivingFriend()
    {
        Unit? friend = null;
        InBattle(
            arrange: (siege, _, _) =>
            {
                Unit stationed = siege.NewUnit(unit => unit.GetName() == "Human Swordsman", preference: static (_, _) => 0);
                friend = stationed;
                return [stationed];
            },
            afterPlacing: null,
            body: (map, hero, _) =>
            {
                Assert.NotNull(friend);
                StandBeside(map, source: hero, other: friend);
                Assert.False(friend.GetAbilityEnabled(AbilityId.Blessed));
                Cast(map, hero: hero, spellId: SpellId.Bless);
                Assert.True(friend.GetAbilityEnabled(AbilityId.Blessed));
            });
    }

    [Fact]
    public void AnimateDeadThroughTheRangedTokenRaisesTheCorpseAndFinalizeRetiresTheRisenTroop()
    {
        Unit? keeper = null;
        InBattle(
            arrange: (siege, _, _) =>
            {
                keeper = siege.NewUnit(unit => unit.GetName() == "Human Swordsman", preference: static (_, _) => 0);
                return [];
            },
            afterPlacing: defender =>
            {
                Unit stationed = keeper!;
                Assert.True(((Army)defender.Owner!).AddUnit(stationed));
                stationed.MovePoints = stationed.Moves;
            },
            body: (map, hero, defender) =>
            {
                StandBeside(map, source: hero, other: defender);
                TacticalBattleUnit corpse = Find(map.Combat, troop: defender)!;
                // The killing blow places the corpse sprite. DestroyObject leaves the unit sprite and no corpse.
                int guard = 0;
                while (corpse.IsEnabled && corpse.HitPoints > 0 && guard < 40)
                {
                    int blow = corpse.HitPoints;
                    if (blow > 49)
                    {
                        blow = 49;
                    }

                    _ = corpse.ExecuteDamage(blow);
                    guard++;
                }

                Assert.False(corpse.IsEnabled);
                Assert.True(corpse.Status.Contains(CombatObjectStatuses.Destroyed));
                Assert.NotNull(Grave(map, unit: corpse));
                Cast(map, hero: hero, spellId: SpellId.AnimateDead);
                Unit risen = Assert.IsType<Unit>(corpse.Troop);
                Assert.True(defender.IsRetired);
                Assert.True(defender.IsDisposed);
                Assert.False(corpse.Status.Contains(CombatObjectStatuses.Destroyed));
                Assert.Equal(hero.Player, risen.Player);
                Assert.True(risen.GetAbilityEnabled(AbilityId.CombatResurrected));
                Assert.False(risen.IsRetired);
                Assert.False(risen.IsDisposed);
                Assert.False(keeper!.IsDisposed);
                Assert.False(hero.IsDisposed);

                map.Combat.Deactivate();
                map.Combat.UpdateStatus();
                map.Combat.Finalize();
                Assert.True(risen.IsRetired);
                Assert.True(risen.IsDisposed);
                Assert.False(keeper.IsDisposed);
                Assert.False(hero.IsDisposed);
            });
    }

    private static void Cast(CombatMap combatMap, Hero hero, SpellId spellId, Action<CombatMap>? watch = null)
    {
        StrategicMap map = combatMap.Engine.StrategicMap;
        Assert.True(map.Synchronized);
        Assert.False(map.ReplaySeedContinuation);
        combatMap.PlaySounds = false;
        Spell spell = map.Engine.GamePack.SpellControl[spellId];
        Verdict allowed = hero.CanCastCombatSpell(spellId);
        Assert.True(allowed.IsAllowed, userMessage: allowed.Text ?? spell.SpellName);
        int manaBefore = map.Players[hero.Player].MagicControl.Mana;
        int pointsBefore = hero.CastingPoints;
        CombatSpellCaster caster = new(null)
        {
            Holder = map.Engine,
            CombatCasterSpellId = spellId,
            CombatCasterSource = hero,
        };
        SpellSweepPlayerInput input = new();
        try
        {
            input.ChooseCombatSpellTarget(caster);
            Assert.Null(input.LastRefusal);
        }
        finally
        {
            if (!caster.IsDisposed)
            {
                caster.Dispose();
            }
        }

        TokenControl control = map.TokenManager.GetTokenControl(hero.Player);
        Assert.True(HasRanged(control), userMessage: input.LastRefusal);
        // Prefetch takes the token off the control while it is still running, so the queue count is not the clock.
        // The sweep waits until the player is ready, and it holds the control so the battle does not change seats.
        TokenExecutor executor = map.TokenManager.TokenExecutor;
        bool held = executor.HoldTokenControl;
        executor.HoldTokenControl = true;
        int frames = 0;
        try
        {
            int index = PlayerIdExtensions.ToOriginal(hero.Player);
            if (executor.ActiveTokenControl is null || executor.ActiveTokenControlIndex != index)
            {
                executor.ActivateTokenControl(index);
            }

            while (frames < ClockCap && !map.TokenManager.PlayerReady(hero.Player))
            {
                map.DefendersSeed = TokenSeed;
                map.TokenManager.Process();
                if (map.CombatMap == combatMap)
                {
                    // A finished comet is still in the list here. The next frame removes it.
                    watch?.Invoke(combatMap);
                    combatMap.NewFrame();
                }

                frames++;
            }
        }
        finally
        {
            executor.HoldTokenControl = held;
        }

        Assert.True(map.TokenManager.PlayerReady(hero.Player), userMessage: $"{spell.SpellName} stayed after {frames.ToString(CultureInfo.InvariantCulture)} frames with {combatMap.Effects.Count.ToString(CultureInfo.InvariantCulture)} effects");
        int spent = manaBefore - map.Players[hero.Player].MagicControl.Mana;
        Assert.Equal(hero.CastingMana(spell), spent);
        Assert.Equal(pointsBefore - hero.CastingMana(spell), hero.CastingPoints);
    }

    private static MapField? Grave(CombatMap map, TacticalBattleUnit unit)
    {
        MapLevel level = map.MapContainer.MapLevels[0];
        for (int y = 0; y < level.Height; y++)
        {
            for (int x = 0; x < level.Width; x++)
            {
                MapField field = level.GetField(x, y: y);
                if (field.FindOwnedChild(TacticalBattleCorpseHexSprite.ClassId) is TacticalBattleCorpseHexSprite sprite && ReferenceEquals(sprite.Unit, unit))
                {
                    return field;
                }
            }
        }

        return null;
    }

    private static bool HasRanged(TokenControl control)
    {
        for (int i = 0; i < control.Count; i++)
        {
            if (control[i] is CombatAbilityRangedTokenEvent)
            {
                return true;
            }
        }

        return false;
    }

    private static int CountOoze(CombatMap map)
    {
        MapLevel level = map.MapContainer.MapLevels[0];
        int count = 0;
        for (int y = 0; y < level.Height; y++)
        {
            for (int x = 0; x < level.Width; x++)
            {
                if (level.GetField(x, y: y).FindOwnedChild(TacticalBattleOozeHexSprite.ClassId) is not null)
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static void StandBeside(CombatMap map, Troop source, Troop other)
    {
        TacticalBattleUnit sourceUnit = Find(map.Combat, troop: source)!;
        TacticalBattleUnit otherUnit = Find(map.Combat, troop: other)!;
        MapField origin = sourceUnit.UnitHexSprite.Owner;
        for (int direction = 1; direction <= HexGeometry.NeighborCount; direction++)
        {
            (int x, int y) = HexGeometry.CenterHexNumberToHex(origin.HexX, hexY: origin.HexY, hexNumber: direction);
            MapField field = map.MapContainer.GetField(x, y, level: 0);
            if (field.FindOwnedChild(TacticalBattleUnitHexSprite.ClassId) is null && field.FindOwnedChild(TacticalBattleOozeHexSprite.ClassId) is null)
            {
                Assert.True(otherUnit.UnitHexSprite.MoveTo(field, moveCost: 0));
                return;
            }
        }

        throw new InvalidOperationException("No hex beside the caster is open.");
    }

    private static TacticalBattleUnit? Find(Battle battle, Troop troop)
    {
        for (int i = 0; i < battle.CombatData.Count; i++)
        {
            if (battle.CombatData[i] is TacticalBattleUnit unit && ReferenceEquals(unit.Troop, troop))
            {
                return unit;
            }
        }

        return null;
    }

    private static void PrepareCaster(Hero hero)
    {
        MultiLevelAbilityData casting = hero.GetAbilityData<MultiLevelAbilityData>(AbilityId.SpellCasting);
        casting.Level = CastingLevel;
        hero.SetCastingPoints(hero.GetCastingPointsMax());
        PlayerMagicControl magic = hero.Engine.StrategicMap.Players[hero.Player].MagicControl;
        magic.CheatEnabled = false;
        magic.SetMana(100_000);
    }

    private static void InBattle(Action<CombatMap, Hero, Unit> body)
        => InBattle(arrange: static (_, _, _) => [], afterPlacing: null, body: body);

    // Opens one tactical battle, runs the body on the first frame, and ends the battle.
    // arrange adds friends to the attacking stack. afterPlacing runs once the armies stand on the map.
    private static void InBattle(
        Func<SiegeBattleTests.Siege, Hero, Unit, IReadOnlyList<Troop>> arrange,
        Action<Unit>? afterPlacing,
        Action<CombatMap, Hero, Unit> body)
    {
        bool done = false;
        ExceptionDispatchInfo? failure = null;
        Hero? hero = null;
        Unit? defender = null;
        SoundSystem? previousSound = AudioHost.SoundSystem;
        AudioHost.SoundSystem = null;
        try
        {
            using SiegeBattleTests.Siege siege = new()
            {
                BeforeFrame = map =>
                {
                    if (!done)
                    {
                        done = true;
                        map.Engine.Hooks.SuppressAI = true;
                        map.PlaySounds = false;
                        try
                        {
                            body(map, hero!, defender!);
                        }
                        catch (Exception error)
                        {
                            failure = ExceptionDispatchInfo.Capture(error);
                        }
                    }

                    if (map.Engine.StrategicMap.CombatMap is not null)
                    {
                        map.EndCombat();
                    }
                },
            };
            hero = siege.SpellOnlyHero(mana: 100_000);
            PrepareCaster(hero);
            defender = siege.NewUnit(unit => unit.GetName() == "Human Swordsman", preference: static (_, _) => 0);
            List<Troop> attackers = [hero, .. arrange(siege, hero, defender)];
            _ = siege.Attack(attackers, defender: defender, melee: null, shooter: null, afterPlacing: () => afterPlacing?.Invoke(defender));
            Assert.True(done);
            failure?.Throw();
        }
        finally
        {
            AudioHost.SoundSystem = previousSound;
        }
    }
}
