using Aow.Game.UI.Controls;

namespace Aow.Game.Tests;

/// <summary>Section 362 of deviations.md. The place of a grip and the position of its bar.</summary>
public sealed class GripScaleTests
{
    [Theory]
    [InlineData(0, 100, 100)]
    [InlineData(0, 100, 517)]
    [InlineData(1, 5, 86)]
    [InlineData(1, 999, 998)]
    [InlineData(0, 6, 41)]
    public void APositionComesBackFromItsPlace(int first, int last, int room)
    {
        for (int position = first; position <= last; position++)
        {
            int place = GripScale.PlaceOf(position, first: first, last: last, room: room);
            Assert.InRange(place, 0, room);
            Assert.Equal(position, GripScale.PositionOf(place, first: first, last: last, room: room));
        }
    }

    [Theory]
    [InlineData(0, 100, 72)]
    [InlineData(1, 999, 86)]
    [InlineData(1, 5, 86)]
    [InlineData(0, 2_000_000_000, 86)]
    public void TheEndsOfTheTrackAreTheEndsOfTheRange(int first, int last, int room)
    {
        Assert.Equal((0, room), (GripScale.PlaceOf(first, first: first, last: last, room: room), GripScale.PlaceOf(last, first: first, last: last, room: room)));
        Assert.Equal((first, last), (GripScale.PositionOf(-9, first: first, last: last, room: room), GripScale.PositionOf(room + 9, first: first, last: last, room: room)));
    }

    [Theory]
    [InlineData(3, 3, 50)]
    [InlineData(3, 2, 50)]
    [InlineData(3, 9, 0)]
    public void ABarThatCannotMoveStaysAtItsFirstPosition(int first, int last, int room)
        => Assert.Equal((0, first), (GripScale.PlaceOf(5, first: first, last: last, room: room), GripScale.PositionOf(20, first: first, last: last, room: room)));

    /// <summary>A comparison with the original keeps its numbers: a track of 78 with a grip of 6 for 0 to 100, and a chance from 1 to 5.</summary>
    [Fact]
    public void TheOriginalStopsBeforeTheEndAndLeavesTheFirstPositionOut()
    {
        Assert.Equal((27, 72, 72), (Place(36), Place(94), Place(100)));
        Assert.Equal(93, GripScale.OriginalPositionOf(72, first: 0, positionCount: 101, trackLength: 78));
        Assert.Equal(18, GripScale.OriginalPlaceOf(1, positionCount: 5, trackLength: 92, gripLength: 6));
        Assert.Equal(1, GripScale.OriginalPositionOf(18, first: 1, positionCount: 5, trackLength: 92));
        Assert.Equal(4, GripScale.OriginalPositionOf(GripScale.OriginalPlaceOf(3, positionCount: 5, trackLength: 92, gripLength: 6) + 1, first: 1, positionCount: 5, trackLength: 92));

        static int Place(int position) => GripScale.OriginalPlaceOf(position, positionCount: 101, trackLength: 78, gripLength: 6);
    }
}
