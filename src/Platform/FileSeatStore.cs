using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Aow.Game.Seats;
using Aow.Rtl;

namespace Aow.Platform;

/// <summary>
/// The files of a seat (deviations.md section 363): the journal with one entry on each line, and the companion of a
/// save. The companion lies beside the save and holds the hash of its content, so a save that was written again
/// without it, or another save of the same name, loads as an ordinary game.
/// </summary>
/// <param name="chooseJournal">Names the journal file of a play that starts.</param>
public sealed class FileSeatStore(Func<string> chooseJournal) : ISeatStore
{
    public const string CompanionSuffix = Rtl.Host.PlayerSaves.CompanionSuffix;

    // The journal of each play whose lines are not all in its file, and the open one at the end.
    private readonly List<JournalFile> _journals = [];

    /// <summary>A store that gives each play the next free journal file of a folder.</summary>
    public static FileSeatStore InFolder(string directory) => new(() =>
    {
        int number = 1;
        while (File.Exists(JournalPath(number)))
        {
            number++;
        }

        return JournalPath(number);

        string JournalPath(int fileNumber) => Path.Combine(directory, FormattableString.Invariant($"journal-{fileNumber}.jsonl"));
    });

    /// <summary>The companion of a save.</summary>
    public static string CompanionOf(string savePath) => savePath + CompanionSuffix;

    /// <summary>Reads the journal of a journal file or of the companion of a save.</summary>
    public static IReadOnlyList<SeatJournalEntry> ReadJournal(string path)
        => path.EndsWith(CompanionSuffix, comparisonType: StringComparison.OrdinalIgnoreCase)
            ? ReadCompanion(path).Play.Journal
            : [.. File.ReadLines(path).Where(static line => line.Length != 0).Select(static line => JsonSerializer.Deserialize<SeatJournalEntry>(line, options: SeatJson.LineOptions)!)];

    public void StartJournal(IReadOnlyList<SeatJournalEntry> entries)
    {
        Write();
        JournalFile journal = new(chooseJournal());
        _journals.Add(journal);
        foreach (SeatJournalEntry entry in entries)
        {
            journal.Add(entry);
        }

        Attempt(() =>
        {
            _ = Directory.CreateDirectory(Path.GetDirectoryName(journal.Path)!);
            File.WriteAllText(journal.Path, contents: "");
        });
        Write();
    }

    public void Append(SeatJournalEntry entry)
    {
        _journals[^1].Add(entry);
        Write();
    }

    public void Save(string saveName, SeatCheckpoint checkpoint) => Attempt(() =>
    {
        string save = RtlHost.Files.HostPath(saveName);
        Companion content = new() { SaveHash = HashOf(save), Play = checkpoint };
        SeatFiles.Replace(CompanionOf(save), content: $"{JsonSerializer.Serialize(content, options: SeatJson.LineOptions)}\n");
    });

    public void SaveResult(SeatResult result)
    {
        string path = ResultOf(_journals[^1].Path), content = result.ToJson();
        Exception? problem = null;
        if (!SeatFiles.Persist(Write))
        {
            HostLog.FallbackAtCallSite(RtlHost.Logger, error: problem!);
        }

        bool Write()
        {
            problem = null;
            try
            {
                SeatFiles.Replace(path, content: content);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                problem = error;
            }

            return problem is null;
        }
    }

    /// <summary>The result of the match whose journal this is: journal-1.jsonl has result-1.json.</summary>
    public static string ResultOf(string journalPath)
        => Path.Combine(Path.GetDirectoryName(journalPath)!, Path.GetFileName(Path.ChangeExtension(journalPath, extension: ".json")).Replace("journal", newValue: "result", comparisonType: StringComparison.Ordinal));

    public (SeatCheckpoint? Play, string? Problem) Load(string saveName)
    {
        try
        {
            string save = RtlHost.Files.HostPath(saveName), path = CompanionOf(save);
            return !File.Exists(path)
                ? (null, $"the save {saveName} has no record of a seat")
                : ReadCompanion(path) is var companion && companion.SaveHash != HashOf(save)
                ? (null, $"the record beside {saveName} is for another save")
                : (companion.Play, null);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return (null, error.Message);
        }
    }

    // The name of the format comes first. What another version holds does not have to fit the types of this one.
    private static Companion ReadCompanion(string path)
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
        string? format = document.RootElement is { ValueKind: JsonValueKind.Object } root && root.TryGetProperty("format", out JsonElement name) ? $"{name}" : null;
        return format == Companion.FormatName
            ? document.Deserialize<Companion>(SeatJson.Options)!
            : throw new JsonException($"{path} has the format {format ?? "without a name"}, and this version reads {Companion.FormatName}");
    }

    private static string HashOf(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));

    // A file that is held open gets its lines with the next entry, also when that one belongs to a newer play.
    private void Write()
    {
        foreach (JournalFile journal in _journals)
        {
            Attempt(journal.Write);
        }

        _ = _journals.RemoveAll(journal => journal.IsWritten && journal != _journals[^1]);
    }

    private static void Attempt(Action action)
    {
        try
        {
            action();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
        }
    }

    private sealed class JournalFile(string path)
    {
        private readonly StringBuilder _unwritten = new();

        public string Path => path;

        public bool IsWritten => _unwritten.Length == 0;

        public void Add(SeatJournalEntry entry) => _unwritten.Append(JsonSerializer.Serialize(entry, options: SeatJson.LineOptions)).Append('\n');

        public void Write()
        {
            if (!IsWritten)
            {
                File.AppendAllText(path, contents: _unwritten.ToString());
                _ = _unwritten.Clear();
            }
        }
    }

    private sealed class Companion
    {
        public const string FormatName = "openaow-seat-save-2";

        public string Format { get; init; } = FormatName;

        /// <summary>The SHA-256 hash of the save file.</summary>
        public required string SaveHash { get; init; }

        public required SeatCheckpoint Play { get; init; }
    }
}
