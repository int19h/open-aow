using Aow.Game.Magic.Abilities;

namespace Aow.Game.Units;

internal static class ArmySelectionMask
{
    public static TroopSelection Read(IReadOnlyList<Troop> units, int selection)
    {
        byte mask = unchecked((byte)selection);
        if (mask == byte.MaxValue)
        {
            return TroopSelection.All(units);
        }

        List<Troop> selected = [];
        for (int i = 0; i < units.Count; i++)
        {
            if ((mask & (1 << i)) != 0)
            {
                selected.Add(units[i]);
            }
        }

        return TroopSelection.Of(units, selected: selected);
    }

    public static int Write(TroopSelection selection, IReadOnlyList<Troop> units)
    {
        if (selection.IsLiveAll)
        {
            return byte.MaxValue;
        }

        int mask = 0;
        for (int i = 0; i < selection.Count; i++)
        {
            int index = IndexOfReference(units, sought: selection[i]);
            if (index < 0)
            {
                throw new InvalidDataException("A selected troop is not in the army.");
            }

            int bit = 1 << index;
            if ((mask & bit) != 0)
            {
                throw new InvalidDataException("A selected troop occurs twice.");
            }

            mask |= bit;
        }

        return mask;
    }

    public static (List<int> UnitIds, bool IsAll) ReadIds(IReadOnlyList<int> unitIds, int selection)
    {
        byte mask = unchecked((byte)selection);
        if (mask == byte.MaxValue)
        {
            return ([.. unitIds], true);
        }

        if (unitIds.Count < 8 && (mask & ~((1 << unitIds.Count) - 1)) != 0)
        {
            throw new InvalidDataException("The selection names a slot outside the offered units.");
        }

        List<int> selected = [];
        for (int i = 0; i < unitIds.Count; i++)
        {
            if ((mask & (1 << i)) != 0)
            {
                selected.Add(unitIds[i]);
            }
        }

        return (selected, false);
    }

    public static int WriteIds(IReadOnlyList<int> selectedUnitIds, IReadOnlyList<int> unitIds, bool isAll)
    {
        if (isAll)
        {
            return byte.MaxValue;
        }

        int mask = 0;
        int previousIndex = -1;
        for (int i = 0; i < selectedUnitIds.Count; i++)
        {
            int index = IndexOfId(unitIds, sought: selectedUnitIds[i]);
            if (index < 0)
            {
                throw new InvalidDataException("A selected unit id is absent from the offered units.");
            }

            if (index <= previousIndex)
            {
                throw new InvalidDataException("Selected unit ids are duplicated or out of army order.");
            }

            mask |= 1 << index;
            previousIndex = index;
        }

        return mask;
    }

    private static int IndexOfReference(IReadOnlyList<Troop> units, Troop sought)
    {
        for (int i = 0; i < units.Count; i++)
        {
            if (ReferenceEquals(units[i], sought))
            {
                return i;
            }
        }

        return -1;
    }

    private static int IndexOfId(IReadOnlyList<int> unitIds, int sought)
    {
        for (int i = 0; i < unitIds.Count; i++)
        {
            if (unitIds[i] == sought)
            {
                return i;
            }
        }

        return -1;
    }
}
