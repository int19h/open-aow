using Aow.Game.Units;

namespace Aow.Game.World.Structures;

public partial class ProductionControl
{
    public int GetProduceUnitLevelMax() => MaximumUnitLevel(true);

    private int MaximumUnitLevel(bool isResearched)
    {
        int result = 0;
        foreach (UnitProduction production in UnitProductions.Reverse())
        {
            if (production.Researched != isResearched || production.UnitIndex < 0)
            {
                continue;
            }

            UnitResource? resource = Engine.GamePack.UnitResources.GetUnitResourceOrNull(production.UnitIndex);
            if (resource is not null && result < resource.Level)
            {
                result = resource.Level;
            }
        }
        return result;
    }
}
