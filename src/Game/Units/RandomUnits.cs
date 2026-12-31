using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.Units;

/// <summary>
/// Fills a unit collection with random units of a budget (PlayerC.PAS <c>FillWithRandomUnits</c>).
/// </summary>
internal static class RandomUnits
{
    private const int UnitDrawAttempts = 50;
    private const int BestValueDrawAttempts = 20;

    // PlayerC.PAS:2263
    internal static int FillWithRandomUnits(UnitIndexList indexes, UnitCollection units, int level, int budget, UnitTypes types) => FillWithRandomUnits(indexes, units, level, budget: budget, types, scratchEnded: null);

    // scratchEnded observes the roster scratch this fill creates and discards. Production passes null.
    internal static int FillWithRandomUnits(UnitIndexList indexes, UnitCollection units, int level, int budget, UnitTypes types, Action<Unit>? scratchEnded)
    {
        bool CanUse(Unit unit)
        {
            bool isUsable = unit.UnitResourceOrNull is not null;
            if (isUsable)
            {
                isUsable = types.Contains(unit.UnitType.ToFlag());
            }

            return isUsable && unit.UnitLevel <= level && units.CanAddUnit(unit);
        }

        Unit testUnit = new(null)
        {
            Holder = units.Holder
        };
        GamePack gamePack = units.Holder.Engine.GamePack;
        int result = 0;
        using (units.Holder.BeginUpdate())
        {
            DelphiRandomGenerator generator = units.Holder.Engine.Random;
            int tries = UnitDrawAttempts;
            while (result < budget && tries != 0)
            {
                tries -= 1;
                // An empty list draws Random(0), which is 0, and reads the list default past the end, -1 unless a load stored another.
                int index = indexes.GetUnitIndex(generator.Next(indexes.Count));
                if (index != -1)
                {
                    testUnit.SetUnitResource(gamePack.UnitResources.GetUnitResourceOrNull(index));
                    if (CanUse(testUnit))
                    {
                        if (testUnit.GetObtainValue() + result > budget)
                        {
                            int bestIndex = index;
                            int attemptsLeft = BestValueDrawAttempts;
                            int bestDifference = Math.Abs(testUnit.GetObtainValue() - (budget - result));
                            do
                            {
                                // The original reads both draws through TIntegerList.Get, so an empty list reads the stored default here too.
                                index = indexes.GetUnitIndex(generator.Next(indexes.Count));
                                if (index != -1 && index != bestIndex)
                                {
                                    testUnit.SetUnitResource(gamePack.UnitResources.GetUnitResourceOrNull(index));
                                    if (CanUse(testUnit))
                                    {
                                        int difference = Math.Abs(testUnit.GetObtainValue() - (budget - result));
                                        if (difference < bestDifference)
                                        {
                                            bestIndex = index;
                                            bestDifference = difference;
                                        }
                                    }
                                }

                                attemptsLeft -= 1;
                            }
                            while (!(attemptsLeft == 0));
                            index = bestIndex;
                        }

                        Unit unit = new(null) { Holder = units.Holder };
                        unit.SetUnitResource(gamePack.UnitResources.GetUnitResourceOrNull(index));
                        _ = units.AddUnit(unit);
                        result += unit.GetObtainValue();
                        tries = UnitDrawAttempts;
                        unit.EndCreationHold();
                    }
                }
            }
        }
        testUnit.Dispose();
        scratchEnded?.Invoke(testUnit);
        return result;
    }
}
