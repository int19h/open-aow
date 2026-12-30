// Mutable scanner icon query (#349 group M5: 0x110C).

using Aow.Game.Session;

namespace Aow.Game.World.Map;

/// <summary>Accumulates scanner icon bits and counts across sprites on one map field.</summary>
public sealed class ScannerIconQuery
{
    /// <summary>The scanner code of the independents. Picture numbers store a race number plus one.</summary>
    public const int IndependentCode = RaceNumber.Independents + 1;

    /// <summary>The scanner code that draws no race. It sits one past the independents.</summary>
    public const int NoRaceCode = RaceNumber.Independents + 2;

    /// <summary>Combined scanner icon word updated by sprites on the field.</summary>
    public int Value { get; set; }
}
