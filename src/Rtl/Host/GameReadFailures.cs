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
/// set that is loaded now. A program error of a load uses that text.
/// <see cref="HoldsSetFile"/> is true when a set file of the set loaded now is recorded. The unit check
/// uses it and shows no box for each missing unit.
/// After <see cref="HandOver"/>, each new game file is queued once. <see cref="ShowPending"/> tells the
/// host after the frame. The platform owns the words and the reimport mark.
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

    /// <summary>Opens the window of one load. A nested load stays in the same window.</summary>
    public static void BeginLoad()
    {
        State state = StateNow();
        if (state.Depth == 0)
        {
            state.Generation++;
            state.LoadGeneration = state.Generation;
        }

        state.Depth++;
    }

    /// <summary>Closes one nested load. The window stays until the next <see cref="BeginLoad"/>.</summary>
    public static void EndLoad()
    {
        State? state = s_state.Value;
        if (state is not null && state.Depth > 0)
        {
            state.Depth--;
        }
    }

    public static void Clear()
    {
        State state = StateNow();
        state.Entries.Clear();
        state.Pending.Clear();
        state.Generation = 0;
        state.LoadGeneration = 0;
        state.Depth = 0;
        state.HandedOver = false;
        state.Tell = null;
    }

    /// <summary>Drops set files recorded for an earlier set. The set that loads next records its own.</summary>
    public static void ClearSetFiles()
        => StateNow().Entries.RemoveAll(entry => entry.SetFile);

    /// <summary>True when <paramref name="fileName"/> is a save, an e-mail file or a player library.</summary>
    public static bool IsPlayerFile(string fileName)
        => fileName.Split(['\\', '/'], options: StringSplitOptions.RemoveEmptyEntries)
            .Any(part => part.Equals("Save", comparisonType: StringComparison.OrdinalIgnoreCase)
                || part.Equals("EmailIn", comparisonType: StringComparison.OrdinalIgnoreCase)
                || part.Equals("EmailOut", comparisonType: StringComparison.OrdinalIgnoreCase)
                || part.Equals("User", comparisonType: StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The host has asked. Later game files are reported once, after the frame, through <paramref name="tell"/>.
    /// </summary>
    public static void HandOver(Action<string> tell)
    {
        State state = StateNow();
        state.Tell = tell;
        state.HandedOver = true;
        foreach (Failure entry in state.Entries)
        {
            entry.Told = true;
        }

        state.Pending.Clear();
    }

    /// <summary>Delivers each queued file once. The frame calls this beside the draw-fault message.</summary>
    public static void ShowPending()
    {
        State? state = s_state.Value;
        if (state is null || state.Pending.Count == 0 || state.Tell is null)
        {
            return;
        }

        Failure[] due = [.. state.Pending];
        state.Pending.Clear();
        foreach (Failure entry in due)
        {
            if (entry.Told)
            {
                continue;
            }

            entry.Told = true;
            try
            {
                state.Tell(entry.Name);
            }
            catch (Exception shown)
            {
                HostLog.HostError(RtlHost.Logger, error: shown, location: "GameReadFailures.ShowPending");
            }
        }
    }

    /// <summary>Records <paramref name="fileName"/> once and writes one log line.</summary>
    public static void Note(string fileName, string reason)
    {
        string name = fileName.Replace('/', '\\');
        State state = StateNow();
        if (state.Entries.Exists(entry => string.Equals(entry.Name, name, comparisonType: StringComparison.OrdinalIgnoreCase)))
        {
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

    private static bool Blamed(State state, Failure entry)
        => entry.SetFile || (state.LoadGeneration > 0 && entry.Generation >= state.LoadGeneration);

    private static string Join(IEnumerable<Failure> entries)
        => string.Join(", ", values: entries.Select(entry => entry.Name));

    private static State StateNow() => s_state.Value ??= new State();

    private sealed class Failure
    {
        public required string Name { get; init; }

        public required int Generation { get; init; }

        public bool SetFile { get; init; }

        public bool Start { get; init; }

        public bool Told { get; set; }
    }

    private sealed class State
    {
        public List<Failure> Entries { get; } = [];

        public List<Failure> Pending { get; } = [];

        public int Generation { get; set; }

        public int LoadGeneration { get; set; }

        public int Depth { get; set; }

        public bool HandedOver { get; set; }

        public Action<string>? Tell { get; set; }
    }
}
