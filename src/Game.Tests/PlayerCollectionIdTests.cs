using Aow.Game.Session;

namespace Aow.Game.Tests;

[Collection("Engine")]
public sealed class PlayerCollectionIdTests
{
    [Fact]
    public void TypedLookupsAndEnumerationsUseTheSameSlots()
    {
        PlayerCollection players = new(null);
        try
        {
            Assert.Same(players[0], players[PlayerId.Independent]);
            Assert.Same(players.FindPlayer(1), players.FindPlayer(PlayerId.Player1));
            Assert.Null(players.FindPlayer(null));
            _ = Assert.Throws<ArgumentNullException>(() => players[null]);
            _ = Assert.Throws<KeyNotFoundException>(() => players[PlayerId.FromInt32(players.Count)]);
            Assert.Equal(players.Count, players.Ids.Count());
            Assert.Equal(players.Count - 1, players.GameIds.Count());
            Assert.Equal(PlayerId.Independent, players.Ids.First());
            Assert.Equal(PlayerId.Player1, players.GameIds.First());
        }
        finally
        {
            players.Dispose();
        }
    }
}
