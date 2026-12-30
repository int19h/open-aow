using Aow.Game.Session;

namespace Aow.Game.Tests;

public sealed class RaceStatusValueBandTests
{
    // The old StatusValueToStatus answers. 21 through 80 are the sixty cases.
    // 18, 19 and 20 sit on the low side. 81, 82 and 83 sit on the high side.
    public static readonly (int Value, Status Expected)[] Answers =
    [
        (18, Status.Hostile),
        (19, Status.Hostile),
        (20, Status.Hostile),
        (21, Status.Wary),
        (22, Status.Wary),
        (23, Status.Wary),
        (24, Status.Wary),
        (25, Status.Wary),
        (26, Status.Wary),
        (27, Status.Wary),
        (28, Status.Wary),
        (29, Status.Wary),
        (30, Status.Wary),
        (31, Status.Wary),
        (32, Status.Wary),
        (33, Status.Wary),
        (34, Status.Wary),
        (35, Status.Wary),
        (36, Status.Wary),
        (37, Status.Wary),
        (38, Status.Wary),
        (39, Status.Wary),
        (40, Status.Wary),
        (41, Status.Neutral),
        (42, Status.Neutral),
        (43, Status.Neutral),
        (44, Status.Neutral),
        (45, Status.Neutral),
        (46, Status.Neutral),
        (47, Status.Neutral),
        (48, Status.Neutral),
        (49, Status.Neutral),
        (50, Status.Neutral),
        (51, Status.Neutral),
        (52, Status.Neutral),
        (53, Status.Neutral),
        (54, Status.Neutral),
        (55, Status.Neutral),
        (56, Status.Neutral),
        (57, Status.Neutral),
        (58, Status.Neutral),
        (59, Status.Neutral),
        (60, Status.Neutral),
        (61, Status.Polite),
        (62, Status.Polite),
        (63, Status.Polite),
        (64, Status.Polite),
        (65, Status.Polite),
        (66, Status.Polite),
        (67, Status.Polite),
        (68, Status.Polite),
        (69, Status.Polite),
        (70, Status.Polite),
        (71, Status.Polite),
        (72, Status.Polite),
        (73, Status.Polite),
        (74, Status.Polite),
        (75, Status.Polite),
        (76, Status.Polite),
        (77, Status.Polite),
        (78, Status.Polite),
        (79, Status.Polite),
        (80, Status.Polite),
        (81, Status.Friendly),
        (82, Status.Friendly),
        (83, Status.Friendly),
    ];

    [Fact]
    public void TheBandsMatchTheOldAnswers()
    {
        Assert.Equal(66, Answers.Length);
        foreach ((int value, Status expected) in Answers)
        {
            Assert.Equal(expected, Race.StatusValueToStatus(value));
        }
    }
}
