// Translated from AoWE.pas.
using Aow.Engine;
using Aow.Engine.Nodes;

using Aow.Formats.Tree;

using Aow.Game.Draw;

using Aow.Game.Magic;
using Aow.Game.Magic.Abilities;

using Aow.Game.World.Map;

namespace Aow.Game.Units;

// (unit ID, ability ID)
public class UnitEnchantment : Enchantment
{
    public new const int ClassId = 135_951;

    // AoWAb.PAS:785
    public UnitEnchantment(CustomNode? owner) : base(null)
        // { Original ignores the supplied owner. }

        => Source = NoSource;

    public int UnitId { get; set; }
    public AbilityId EnchantmentAbilityId { get; set; }

    // AoWAb.PAS:797
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        EnchantmentAbilityId = persister.Id("EnchantmentAbilityId", value: EnchantmentAbilityId, width: IdWidth.Int32, fallback: 0);
        UnitId = persister.Int32("UnitId", value: UnitId);
    }

    // AoWAb.PAS:804
    public override string GetName()
    {
        StrategicMap? strategicMap = Engine.StrategicMapOrNull;
        if (strategicMap is not null)
        {
            Troop? source = strategicMap.UnitControl.FindUnit(UnitId);
            return source is not null
                ? Engine.GamePack.AbilityControl[EnchantmentAbilityId].GetName(source)
                : Engine.GamePack.AbilityControl[EnchantmentAbilityId].GetName(null);
        }
        else
        {
            return Engine.GamePack.AbilityControl[EnchantmentAbilityId].GetName(null);
        }
    }

    // AoWAb.PAS:831
    public override string GetBinding()
    {
        Troop? source = Engine.StrategicMap.UnitControl.FindUnit(UnitId);
        return source is not null ? source.GetName() : "";
    }

    // AoWAb.PAS:820
    public override int AIUpkeepPriority
    {
        get
        {
            Troop? source = Engine.StrategicMap.UnitControl.FindUnit(UnitId);
            return source is not null
                ? Engine.GamePack.AbilityControl.GetAbility<UnitEnchantmentAbility>(EnchantmentAbilityId).GetAIUpkeepPriority(source)
                : 0;
        }
    }

    // AoWAb.PAS:859
    public override MapCoordinate Location
    {
        get
        {
            Troop? source = Engine.StrategicMap.UnitControl.FindUnit(UnitId);
            return source is not null ? source.Location : MapCoordinate.None;
        }
    }

    // AoWAb.PAS:874
    public override bool Dispel()
    {
        Troop? source = Engine.StrategicMap.UnitControl.FindUnit(UnitId);
        return source is not null && source.RemoveAbility(EnchantmentAbilityId);
    }

    // AoWAb.PAS:842
    public override void Select()
    {
        MapCoordinate location = Location;
        int hexX = location.X;
        int hexY = location.Y;
        int hexLevel = location.MapLevel;
        if (location.IsPlaced)
        {
            StrategicMap strategicMap = Engine.StrategicMap;
            if (strategicMap.Visible(hexX, hexY, mapLevel: hexLevel, radius: 0))
            {
                ArmyHexSprite? armyHexSprite = strategicMap.MapContainer.GetField(hexX, hexY, hexLevel).FindArmyHexSprite();
                if (armyHexSprite is not null)
                {
                    strategicMap.Select(armyHexSprite, center: true);
                }
            }
            else
            {
                string binding = GetBinding();
                string message = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: GameText.IsOutOfSightFormat), arguments: [binding]);
                Engine.StrategicMap.ShowMessage(message);
            }
        }
    }
}
