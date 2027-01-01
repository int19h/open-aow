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
    public const string CompanionSuffix = ".seat.json";
    private const string WrittenSuffix = ".tmp";

    private readonly StringBuilder _unwritten = new();
    private string? _journal;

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
        _ = _unwritten.Clear();
        _journal = chooseJournal();
        foreach (SeatJournalEntry entry in entries)
        {
            AppendLine(entry);
        }

        Attempt(() =>
        {
            _ = Directory.CreateDirectory(Path.GetDirectoryName(_journal)!);
            File.WriteAllText(_journal, contents: "");
        });
        Write();
    }

    public void Append(SeatJournalEntry entry)
    {
        AppendLine(entry);
        Write();
    }

    public void Save(string saveName, SeatCheckpoint checkpoint) => Attempt(() =>
    {
        string save = RtlHost.Files.HostPath(saveName), companion = CompanionOf(save), written = companion + WrittenSuffix;
        Companion content = new() { SaveHash = HashOf(save), Play = checkpoint };
        File.WriteAllText(written, contents: $"{JsonSerializer.Serialize(content, options: SeatJson.Options)}\n");
        File.Move(written, destFileName: companion, overwrite: true);
    });

    public SeatCheckpoint? Load(string saveName)
    {
        SeatCheckpoint? checkpoint = null;
        Attempt(() =>
        {
            string save = RtlHost.Files.HostPath(saveName), path = CompanionOf(save);
            if (!File.Exists(path))
            {
                return;
            }

            Companion companion = ReadCompanion(path);
            if (companion.SaveHash == HashOf(save))
            {
                checkpoint = companion.Play;
            }
            else
            {
                HostLog.Warning(RtlHost.Logger, text: $"{path} belongs to another content of this save. The game loads without it.");
            }
        });
        return checkpoint;
    }

    private static Companion ReadCompanion(string path)
        => JsonSerializer.Deserialize<Companion>(File.ReadAllText(path), options: SeatJson.Options) is { Format: Companion.FormatName } companion
            ? companion
            : throw new JsonException($"{path} is not a {Companion.FormatName} file.");

    private static string HashOf(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));

    private void AppendLine(SeatJournalEntry entry) => _unwritten.Append(JsonSerializer.Serialize(entry, options: SeatJson.LineOptions)).Append('\n');

    // A file that is held open gets its lines with the next entry.
    private void Write() => Attempt(() =>
    {
        File.AppendAllText(_journal!, contents: _unwritten.ToString());
        _ = _unwritten.Clear();
    });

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

    private sealed class Companion
    {
        public const string FormatName = "openaow-seat-save-1";

        public string Format { get; init; } = FormatName;

        /// <summary>The SHA-256 hash of the save file.</summary>
        public required string SaveHash { get; init; }

        public required SeatCheckpoint Play { get; init; }
    }
}
