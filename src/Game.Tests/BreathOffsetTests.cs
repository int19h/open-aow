using Aow.Game.Combat;
using Aow.Game.Commands;
using Aow.Game.World.Map;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 515. The aim of a breath is rounded from a sine and a cosine, and each platform has its own functions for
/// them. The 240 aims of the game (even and odd columns, six directions, twenty strikes) are the same on all of them.
/// </summary>
public sealed class BreathOffsetTests
{
    private const int StrikeCount = 20;

    // The first ten strikes sweep over the cone, and the last ten sweep back.
    [Theory]
    [InlineData(1, "-64,17 -52,11 -40,6 -27,3 -13,1 0,0 13,1 27,3 40,6 52,11")]
    [InlineData(2, "-49,-55 -37,-47 -26,-36 -16,-25 -7,-13 0,0 6,14 11,28 14,43 15,58")]
    [InlineData(3, "-49,55 -37,47 -26,36 -16,25 -7,13 0,0 6,-14 11,-28 14,-43 15,-58")]
    [InlineData(4, "-64,-17 -52,-11 -40,-6 -27,-3 -13,-1 0,0 13,-1 27,-3 40,-6 52,-11")]
    [InlineData(5, "49,55 37,47 26,36 16,25 7,13 0,0 -6,-14 -11,-28 -14,-43 -15,-58")]
    [InlineData(6, "49,-55 37,-47 26,-36 16,-25 7,-13 0,0 -6,14 -11,28 -14,43 -15,58")]
    public void TheAimOfABreathIsTheSameOnEveryPlatform(int aim, string expectedOffsets)
    {
        string[] offsets = expectedOffsets.Split(' ');
        for (int column = 10; column <= 11; column++)
        {
            (int targetX, int targetY) = HexGeometry.CenterHexNumberToHex(column, 10, hexNumber: TacticalTables.BreathHexNumber[(aim * TacticalTables.BreathDirectionEntryCount) - 3]);
            (int x1, int y1) = HexGeometry.HexToPixel(column, 10);
            (int x2, int y2) = HexGeometry.HexToPixel(targetX, targetY);
            for (int strike = 0; strike < StrikeCount; strike++)
            {
                (int x, int y) = CombatAbilityRangedTokenEvent.BreathOffset(x1, y1, x2, y2, strikeIndex: strike);
                Assert.Equal(offsets[Math.Min(strike, val2: StrikeCount - 1 - strike)], actual: $"{x},{y}");
            }
        }
    }
}
