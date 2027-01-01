namespace Aow.Game.Seats;

/// <summary>The link between the game and the program that plays a seat. The game thread calls it, and no call waits.</summary>
public interface ISeatExchange
{
    /// <summary>Keeps the newest status for <see cref="Send"/>. An older one that did not go out yet is dropped.</summary>
    void Publish(SeatStatus status);

    /// <summary>Sends the kept status. One that cannot go out now stays for the next call.</summary>
    void Send();

    /// <summary>Takes the next reply, or null when there is none.</summary>
    string? TakeReply();
}
