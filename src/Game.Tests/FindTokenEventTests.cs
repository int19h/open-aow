using Aow.Game.Commands;
using Aow.Game.Net;

namespace Aow.Game.Tests;

// FindTokenEvent has no product caller. The fact holds the first of two equal class ids, a class id
// that is not in the list, and an empty list. A reference list takes no empty slot.
[Collection("Engine")]
[EngineState]
public sealed class FindTokenEventTests
{
    [Fact]
    public void FindTokenEventKeepsTheFirstClass()
    {
        TokenEventList empty = new(null) { Holder = EngineFixture.Engine };
        Assert.Equal(-1, empty.FindTokenEvent(1));

        TokenEventList events = new(null) { Holder = EngineFixture.Engine };
        TokenEvent first = new(null) { Holder = EngineFixture.Engine };
        TokenEvent second = new(null) { Holder = EngineFixture.Engine };
        events.Add(first);
        events.Add(second);
        int classId = first.EngineClass.ClassId;
        Assert.Equal(classId, second.EngineClass.ClassId);
        Assert.Equal(0, events.FindTokenEvent(classId));
        Assert.Equal(-1, events.FindTokenEvent(classId + 1));
    }
}
