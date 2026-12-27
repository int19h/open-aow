namespace Aow.Rtl.Host;

/// <summary>
/// Game files this process did not read. The list holds set files, image libraries and dictionaries.
/// The host calls <see cref="Open"/> when it starts, before any other flow, so a forked flow shares
/// the same list. A first note inside a fork does not build a private list the host never sees.
/// </summary>
/// <remarks>
/// <see cref="Any"/> and <see cref="Text"/> list every entry still held. A test uses them to see that
/// a file was recorded. A load error and a failed start do not.
/// <see cref="StartAny"/> and <see cref="StartText"/> list entries recorded before <see cref="HandOver"/>.
/// The failed-start message, the host ask and the outer catch of each host use those.
/// <see cref="LoadBlameText"/> lists entries recorded since <see cref="BeginLoad"/>, and set files of the
/// set that is loaded now. A program error of a load uses that text. A file already recorded takes the
/// generation of the present load, so a second failure of the same file is still named.
/// <see cref="HoldsSetFile"/> is true when a set file of the set loaded now is recorded. The unit check
/// uses it and shows no box for each missing unit.
/// After <see cref="HandOver"/>, each new game file is queued once. A known name is not queued again.
/// <see cref="ShowPending"/> delivers every name that waited for the frame, as one list.
/// The platform owns the words and the reimport mark.
/// <see cref="Holds"/> is true for a file in the list. A relative library name matches a held path that ends with it.
/// <see cref="IsPlayerFile"/> reads only the part of the path below <see cref="UseGameFolder"/>.
/// </remarks>
public static class GameReadFailures
{
    private static readonly AsyncLocal<State?> s_state = new();

    public static bool Any => s_state.Value is State state && state.Entries.Count > 0;

    /// <summary>True when an entry was recorded before the host took over.</summary>
    public static bool StartAny => s_state.Value is State state && state.Entries.Exists(entry => entry.Start);

    /// <summary>True when a set file of the set loaded now is recorded. Unit checks stay quiet while this is true.</summary>
    public static bool HoldsSetFile
        => s_state.Value?.Entries.Exists(entry => entry.SetFile) == true;

    public static string Text => s_state.Value is not State state ? "" : Join(state.Entries);

    /// <summary>The names recorded before the host took over.</summary>
    public static string StartText
        => s_state.Value is not State state ? "" : Join(state.Entries.Where(entry => entry.Start));

    /// <summary>
    /// Names a load error blames. An entry counts when it was recorded since this load began, or it
    /// is a set file of the set loaded now.
    /// </summary>
    public static string LoadBlameText
        => s_state.Value is not State state ? "" : Join(state.Entries.Where(entry => Blamed(state, entry)));

    /// <summary>Creates the shared list on this flow when the host starts.</summary>
    public static void Open() => _ = StateNow();

    /// <summary>Starts one load. The next call starts another.</summary>
    public static void BeginLoad() => StateNow().Generation++;

    public static void Clear()
    {
        State state = StateNow();
        state.Entries.Clear();
        state.Pending.Clear();
        state.Generation = 0;
        state.HandedOver = false;
        state.Tell = null;
    }

    /// <summary>Drops set files recorded for an earlier set. The set that loads next records its own.</summary>
    public static void ClearSetFiles()
        => StateNow().Entries.RemoveAll(entry => entry.SetFile);

    /// <summary>
    /// The startup directory. <see cref="IsPlayerFile"/> reads the path below this folder, so a
    /// folder named User or Save above the game is not a player file.
    /// </summary>
    public static void UseGameFolder(string folder)
        => StateNow().GameFolder = folder.Replace('/', '\\').TrimEnd('\\');

    /// <summary>True when <paramref name="fileName"/> is a save, an e-mail file or a player library.</summary>
    public static bool IsPlayerFile(string fileName)
        => BelowGameFolder(fileName).Split(['\\', '/'], options: StringSplitOptions.RemoveEmptyEntries)
            .Any(part => part.Equals("Save", comparisonType: StringComparison.OrdinalIgnoreCase)
                || part.Equals("EmailIn", comparisonType: StringComparison.OrdinalIgnoreCase)
                || part.Equals("EmailOut", comparisonType: StringComparison.OrdinalIgnoreCase)
                || part.Equals("User", comparisonType: StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The host has asked. Files noted after this wait for the frame, and <paramref name="tell"/> receives every name that waited.
    /// </summary>
    public static void HandOver(Action<IReadOnlyList<string>> tell)
    {
        State state = StateNow();
        state.Tell = tell;
        state.HandedOver = true;
        state.Pending.Clear();
    }

    /// <summary>
    /// Delivers the files that waited for this frame, as one list. The frame calls this before the draw-fault message.
    /// Returns whether the list was delivered.
    /// </summary>
    public static bool ShowPending()
    {
        State? state = s_state.Value;
        if (state is null || state.Pending.Count == 0 || state.Tell is null)
        {
            return false;
        }

        string[] names = [.. state.Pending.Select(static entry => entry.Name)];
        state.Pending.Clear();
        try
        {
            state.Tell(names);
            return true;
        }
        catch (Exception shown)
        {
            HostLog.HostError(RtlHost.Logger, error: shown, location: "GameReadFailures.ShowPending");
            return false;
        }
    }

    /// <summary>
    /// True when <paramref name="fileName"/> is a held file. A relative name matches a held path that ends with it.
    /// </summary>
    internal static bool Holds(string fileName)
    {
        if (fileName.Length == 0 || s_state.Value is not State state)
        {
            return false;
        }

        string asked = fileName.Replace('/', '\\');
        return state.Entries.Exists(entry =>
            entry.Name.Equals(asked, comparisonType: StringComparison.OrdinalIgnoreCase)
            || entry.Name.EndsWith("\\" + asked, comparisonType: StringComparison.OrdinalIgnoreCase)
            || asked.EndsWith("\\" + entry.Name, comparisonType: StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Records <paramref name="fileName"/> once and writes one log line. A known name takes the generation of now.</summary>
    public static void Note(string fileName, string reason)
    {
        string name = fileName.Replace('/', '\\');
        State state = StateNow();
        Failure? known = state.Entries.Find(entry => string.Equals(entry.Name, name, comparisonType: StringComparison.OrdinalIgnoreCase));
        if (known is not null)
        {
            known.Generation = state.Generation;
            return;
        }

        bool setFile = name.EndsWith(".pfs", comparisonType: StringComparison.OrdinalIgnoreCase);
        Failure failure = new()
        {
            Name = name,
            Generation = state.Generation,
            SetFile = setFile,
            Start = !state.HandedOver,
        };
        state.Entries.Add(failure);
        if (state.HandedOver)
        {
            state.Pending.Add(failure);
        }

        HostLog.Error(RtlHost.Logger, text: $"A game file was not read: {name}. {reason}");
    }

    /// <summary>Records <paramref name="fileName"/> when it is a game file. A player file is left out.</summary>
    public static void NoteGameFile(string fileName, string reason)
    {
        if (!IsPlayerFile(fileName))
        {
            Note(fileName, reason: reason);
        }
    }

    private static string BelowGameFolder(string fileName)
    {
        string name = fileName.Replace('/', '\\');
        string folder = s_state.Value?.GameFolder ?? "";
        bool outside = folder.Length == 0
            || !name.StartsWith(folder, comparisonType: StringComparison.OrdinalIgnoreCase)
            || (name.Length != folder.Length && name[folder.Length] != '\\');
        return outside ? name : name.Length == folder.Length ? "" : name[(folder.Length + 1)..];
    }

    private static bool Blamed(State state, Failure entry)
        => entry.SetFile || (state.Generation > 0 && entry.Generation >= state.Generation);

    private static string Join(IEnumerable<Failure> entries)
        => string.Join(", ", values: entries.Select(entry => entry.Name));

    private static State StateNow() => s_state.Value ??= new State();

    private sealed class Failure
    {
        public required string Name { get; init; }

        public required int Generation { get; set; }

        public bool SetFile { get; init; }

        public bool Start { get; init; }
    }

    private sealed class State
    {
        public List<Failure> Entries { get; } = [];

        public List<Failure> Pending { get; } = [];

        public int Generation { get; set; }

        public string GameFolder { get; set; } = "";

        public bool HandedOver { get; set; }

        public Action<IReadOnlyList<string>>? Tell { get; set; }
    }
}
