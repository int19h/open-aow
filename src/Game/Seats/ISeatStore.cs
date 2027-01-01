namespace Aow.Game.Seats;

/// <summary>Keeps the journal of a seat and the play beside each save. No call fails: a file that cannot be read or written is a line in the log.</summary>
public interface ISeatStore
{
    /// <summary>Starts the journal of a play with the entries that a loaded game brings.</summary>
    void StartJournal(IReadOnlyList<SeatJournalEntry> entries);

    void Append(SeatJournalEntry entry);

    /// <summary>Keeps the play beside a save that the game just wrote.</summary>
    void Save(string saveName, SeatCheckpoint checkpoint);

    /// <summary>Writes the result of the match beside the journal of the newest play.</summary>
    void SaveResult(SeatResult result);

    /// <summary>The play that was kept beside a save, or null and the reason when there is none for exactly this save.</summary>
    (SeatCheckpoint? Play, string? Problem) Load(string saveName);
}
