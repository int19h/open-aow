namespace Aow.Game.Seats;

/// <summary>The link between the game and the program that plays a seat. The game thread calls it, and no call waits.</summary>
public interface ISeatExchange
{
    /// <summary>Keeps the newest status for <see cref="Send"/>. An older one that did not go out yet is dropped.</summary>
    void Publish(SeatStatus status);

    /// <summary>Sends the kept status. One that cannot go out now stays for the next call.</summary>
    void Send();

    /// <summary>Starts a play and returns its number, from 1 on. Each request of the play has the number, so a reply for another play never fits.</summary>
    int StartPlay();

    /// <summary>Throws away a reply that nobody asked for.</summary>
    /// <returns>Whether no reply is there now.</returns>
    bool DropReply();

    /// <summary>Takes the next reply, or null when there is none.</summary>
    string? TakeReply();
}
