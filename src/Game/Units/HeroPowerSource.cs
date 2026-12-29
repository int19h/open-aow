// Translated from AoWE.pas.
using Aow.Engine.Nodes;

using Aow.Game.Draw;

using Aow.Game.Magic.Abilities;

using Aow.Game.World.Map;

using Aow.Game.World.Structures;

namespace Aow.Game.Units;

// Hero
public class HeroPowerSource(CustomNode? owner) : PowerSource(owner)
{
    // The hero constructor sets it in the initializer. The class registry creates one without it.
    public Hero Hero { get; init; } = null!;

    // Hero.PAS:587
    public override string Name() => Hero.HeroName;

    // Hero.PAS:592
    public override int Power() => Hero.GetPowerGeneration();

    // Hero.PAS:610
    public override MapCoordinate Location => Hero.Location;

    // Hero.PAS:597
    public override void Select()
    {
        MapCoordinate location = Location;
        int x = location.X;
        int y = location.Y;
        int mapLevel = location.MapLevel;
        if (location.IsPlaced)
        {
            StrategicMap strategicMap = Engine.StrategicMap;
            ArmyHexSprite? armyHexSprite = strategicMap.MapContainer.GetField(x, y, mapLevel).FindArmyHexSprite();
            if (armyHexSprite is not null)
            {
                strategicMap.Select(armyHexSprite, center: true);
            }
        }
    }
}
