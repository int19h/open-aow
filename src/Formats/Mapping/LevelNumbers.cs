namespace Aow.Formats.Mapping;

/// <summary>
/// The numbers of the levels of a map, in the order of the levels. In the game the number of a level
/// is its position. The editor of the original removes a level and leaves the numbers of the others,
/// so a map of it can hold the levels 0 and 2, or 0, 2 and 2 (deviations.md section 356).
/// </summary>
public sealed class LevelNumbers(IReadOnlyList<int> numbers)
{
    public int Count => numbers.Count;

    /// <summary>Whether each number is the position of its level already.</summary>
    public bool ArePositions
    {
        get
        {
            for (int position = 0; position < numbers.Count; position++)
            {
                if (numbers[position] != position)
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>The position of the level with this number, or null when no level or more than one has it.</summary>
    public int? PositionOf(int number)
    {
        int? found = null;
        for (int position = 0; position < numbers.Count; position++)
        {
            if (numbers[position] == number)
            {
                if (found is not null)
                {
                    return null;
                }

                found = position;
            }
        }

        return found;
    }

    /// <summary>The numbers, for a message.</summary>
    public override string ToString() => string.Join(", ", values: numbers);
}
