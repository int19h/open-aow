namespace Aow.Game.Seats;

/// <summary>The link between the game and the program that plays a seat. The game thread calls it, and no call waits.</summary>
public interface ISeatExchange
{
    /// <summary>Keeps the newest status for <see cref="Send"/>. An older one that did not go out yet is dropped.</summary>
    void Publish(SeatStatus status);

    /// <summary>Sends the kept status. One that cannot go out now stays for the next call.</summary>
    void Send();

    /// <summary>Sends the last status of a play. No call comes after it, so it tries again for a moment while the other side reads the file.</summary>
    void SendLast();

    /// <summary>Starts a play and returns its number. Each request of the play has the number, so a reply for another play never fits.</summary>
    /// <param name="previousNumber">The number of the play that a loaded game goes on with, or 0. The new number is higher.</param>
    int StartPlay(int previousNumber);

    /// <summary>Why no reply for the open request comes anymore, or null while the game can wait for one.</summary>
    string? SilenceReason { get; }

    /// <summary>Throws away a reply that nobody asked for.</summary>
    /// <returns>Whether no reply is there now.</returns>
    bool DropReply();

    /// <summary>Takes the next reply, or null when there is none.</summary>
    string? TakeReply();
}
