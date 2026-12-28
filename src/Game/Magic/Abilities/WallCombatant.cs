// Translated from AoWE.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;

using Aow.Game.Units;

namespace Aow.Game.Magic.Abilities;

// WallType. HitPoints. Hits
public class WallCombatant(CustomNode? owner) : Troop(owner)
{
    private WallType _wallType;

    public int HitPoints { get; set; }

    private int _hits;

    public void SetHits(int value) => _hits = value;

    public override int Hits => _hits;

    // Unit.PAS:2510
    public override int GetDefense() => 0;

    // Unit.PAS:2514
    public override int GetHitPoints() => HitPoints;

    // Unit.PAS:2503
    public override DamageTypes ImmunityTypes => AbilityRules.AllDamageTypesForWallImmunity & ~AbilityRules.WallDamageTypes;

    // Unit.PAS:2522
    public override string GetName()
    {
        return _wallType switch
        {
            WallType.Wood => AbilityRules.TranslateResourceString(Engine, text: GameText.WoodenWallText),
            WallType.Stone => AbilityRules.TranslateResourceString(Engine, text: GameText.StoneWallText),
            WallType.None => AbilityRules.TranslateResourceString(Engine, text: GameText.UndefinedText),
            _ => "",
        };
    }

    // Unit.PAS:2530
    public override UnitType UnitType => UnitType.Machine;

    // Unit.PAS:2494
    public void SetWallType(WallType wallType)
    {
        _wallType = wallType;
        _hits = _wallType == WallType.Stone ? 10 : 5;

        HitPoints = _hits;
    }
}
