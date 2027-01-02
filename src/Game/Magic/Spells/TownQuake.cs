// Translated from CitySpells.pas.
using Aow.Engine.Nodes;
using Aow.Game.Combat;
using Aow.Game.Commands;
using Aow.Game.Draw;

using Aow.Game.Events;

using Aow.Game.Magic.Abilities;

using Aow.Game.Units;

using Aow.Game.World.Structures;
using Aow.Rtl;

namespace Aow.Game.Magic.Spells;

public class TownQuake : CityTargetSpell
{
    public override SpellPurpose Purpose => SpellPurpose.Raid;

    // CitySpells.pas:848. The chance, out of this roll, that the quake tears the wall down.
    private const int WallCollapseRoll = 10;
    private const int WallCollapseChance = 7;

    // CitySpells.pas:764
    public TownQuake(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.TownQuake)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: s_townQuakeText);
        CityTargetMode = CityTargetModes.Enemy;
    }

    // CitySpells.pas:820
    protected override bool ExecuteTokenEvent(CityTargetSpellTokenEvent tokenEvent, Troop source, int executeCount)
    {
        City targetCity;
        if (executeCount == 0)
        {
            targetCity = tokenEvent.GetSelectedCity();
            PlayDefaultCityEffects(source, targetCity);
            targetCity.StartTownQuake();
            try
            {
                _ = targetCity.ValidateObservation(source.Player);
            }
            catch
            {
                // A spell that fails gets no later step, which ends the quake (deviations.md section 274).
                targetCity.StopTownQuake();
                throw;
            }

            return true;
        }
        else
        {
            if (executeCount == 50)
            {
                targetCity = tokenEvent.GetSelectedCity();
                targetCity.StopTownQuake();
                ArmyHSList armies = new(null)
                {
                    Holder = CreationHolder()
                };
                if (Engine.StrategicMap.Random(WallCollapseRoll) < WallCollapseChance)
                {
                    targetCity.SetWallType(0);
                }

                _ = targetCity.ListArmies(armies);
                for (int i = 0, last = armies.Count - 1; i <= last; i++)
                {
                    TriggerArmyDamage(source, armyHexSprite: armies[i]);
                }

                armies.Dispose();
                CastingDone(source, mana: tokenEvent.EventMana);
                return false;
            }
            else
            {
                return true;
            }
        }
    }

    // CitySpells.pas:812
    public override bool ValidTargetCity(Troop source, City targetCity)
    {
        bool result = base.ValidTargetCity(source, targetCity);
        return result && !targetCity.Enchantments.Contains(CityEnchantmentIds.AntiMagicShell);
    }

    // CitySpells.pas:773
    public void TriggerArmyDamage(Troop source, ArmyHexSprite armyHexSprite)
    {
        ArmyEventLog log = new(null, holder: CreationHolder())
        {
            ArmyText = AbilityRules.TranslateResourceString(Engine, text: s_townQuakeDamageText),
            Player = source.Player,
        };
        string townQuake = AbilityRules.TranslateResourceString(Engine, text: s_townQuakeText);
        _ = log.ArmyMessages.Add(townQuake);
        log.ArmyIcon = 2;
        log.ArmyView.Setup(armyHexSprite.Army, units: TroopSelection.All(armyHexSprite.Army));
        using (armyHexSprite.Army.BeginUpdate())
        {
            bool isDamaged = false;
            for (int i = 0, last = armyHexSprite.Army.Units.Count - 1; i <= last; i++)
            {
                Troop? troop = armyHexSprite.Army.Units[i];
                int damage = troop.ExecuteDamageRole(7, damage: 5, damageTypes: DamageTypes.Physical);
                if (damage > troop.GetHitPoints())
                {
                    damage = troop.GetHitPoints();
                }

                if (damage > 0)
                {
                    troop.SetHitPoints((sbyte)(troop.GetHitPoints() - damage));
                    isDamaged = true;
                }

                log.DamageValues.Add(damage.TruncateToByte());
                log.DamageTypes.Add(7);
            }

            if (isDamaged)
            {
                log.ValidateGameOver();
                EventLog.DistributeLocationEventLog(y: armyHexSprite.HexY, mapLevel: armyHexSprite.HexLevel, x: armyHexSprite.HexX, log: log, player: armyHexSprite.Army.Player, execute: true);
            }

            armyHexSprite.Army.Validate();
        }
    }

    private static readonly string s_townQuakeDamageText = "Town Quake Damage";
    private static readonly string s_townQuakeText = "Town Quake";
}
