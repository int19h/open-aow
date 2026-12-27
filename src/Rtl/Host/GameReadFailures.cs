namespace Aow.Rtl.Host;

// Game files this process did not read. A file of layer user is a player-folder file.
public static class GameReadFailures
{
    private static readonly AsyncLocal<State?> s_state = new();

    public static bool Any => s_state.Value is State state && state.Entries.Count > 0;

    public static bool StartAny => s_state.Value is State state && state.Entries.Exists(static entry => entry.Start);

    public static bool StartHasGameFile
        => s_state.Value is State state && state.Entries.Exists(static entry => entry.Start && !entry.PlayerFolder);

    public static bool HoldsSetFile
        => s_state.Value?.Entries.Exists(static entry => entry.SetFile) == true;

    public static string Text => s_state.Value is not State state ? "" : Join(state.Entries);

    public static string StartText
        => s_state.Value is not State state ? "" : Join(state.Entries.Where(static entry => entry.Start && !entry.PlayerFolder));

    public static string LoadBlameText
        => s_state.Value is not State state ? "" : Join(state.Entries.Where(entry => Blamed(state, entry)));

    public static string[] NotedNames(bool playerFolder, bool startOnly)
        => s_state.Value is not State state
            ? []
            : [.. state.Entries.Where(entry => entry.PlayerFolder == playerFolder && (!startOnly || entry.Start)).Select(static entry => entry.Name)];

    public static void Open() => _ = StateNow();

    public static void BeginLoad() => StateNow().Generation++;

    public static void Clear()
    {
        State state = StateNow();
        state.Entries.Clear();
        state.Pending.Clear();
        state.Generation = 0;
        state.Tell = null;
    }

    public static void ClearSetFiles()
        => StateNow().Entries.RemoveAll(static entry => entry.SetFile);

    public static void UseGameFolder(string folder)
        => StateNow().GameFolder = folder.Replace('/', '\\').TrimEnd('\\');

    public static bool IsPlayerFile(string fileName)
        => BelowGameFolder(fileName).Split(['\\', '/'], options: StringSplitOptions.RemoveEmptyEntries)
            .Any(part => part.Equals("Save", comparisonType: StringComparison.OrdinalIgnoreCase)
                || part.Equals("EmailIn", comparisonType: StringComparison.OrdinalIgnoreCase)
                || part.Equals("EmailOut", comparisonType: StringComparison.OrdinalIgnoreCase)
                || part.Equals("User", comparisonType: StringComparison.OrdinalIgnoreCase));

    public static bool IsPlayerFolder(string fileName)
    {
        string name = fileName.Replace('/', '\\');
        return s_state.Value?.Entries.Exists(entry => entry.PlayerFolder && string.Equals(entry.Name, name, comparisonType: StringComparison.OrdinalIgnoreCase)) == true;
    }

    public static void HandOver(Action<IReadOnlyList<string>> tell)
    {
        State state = StateNow();
        state.Tell = tell;
        state.Pending.Clear();
    }

    public static void ShowPending()
    {
        State? state = s_state.Value;
        if (state is null || state.Pending.Count == 0 || state.Tell is null)
        {
            return;
        }

        string[] names = [.. state.Pending.Select(static entry => entry.Name)];
        state.Pending.Clear();
        try
        {
            state.Tell(names);
        }
        catch (Exception shown)
        {
            HostLog.HostError(RtlHost.Logger, error: shown, location: "GameReadFailures.ShowPending");
        }
    }

    public static void Note(string fileName, string reason, bool playerFolder = false)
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
            Start = state.Tell is null,
            PlayerFolder = playerFolder,
        };
        state.Entries.Add(failure);
        if (state.Tell is not null)
        {
            state.Pending.Add(failure);
        }

        HostLog.Error(RtlHost.Logger, text: $"A game file was not read: {name}. {reason}");
    }

    public static void NoteGameFile(string fileName, string reason)
    {
        if (IsPlayerFile(fileName))
        {
            return;
        }

        Note(fileName, reason: reason, playerFolder: RtlHost.Files.Layer(fileName) == "user");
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
        => !entry.PlayerFolder && (entry.SetFile || (state.Generation > 0 && entry.Generation == state.Generation));

    private static string Join(IEnumerable<Failure> entries)
        => string.Join(", ", values: entries.Select(static entry => entry.Name));

    private static State StateNow() => s_state.Value ??= new State();

    private sealed class Failure
    {
        public required string Name { get; init; }

        public required int Generation { get; set; }

        public bool SetFile { get; init; }

        public bool Start { get; init; }

        public bool PlayerFolder { get; init; }
    }

    private sealed class State
    {
        public List<Failure> Entries { get; } = [];

        public List<Failure> Pending { get; } = [];

        public int Generation { get; set; }

        public string GameFolder { get; set; } = "";

        public Action<IReadOnlyList<string>>? Tell { get; set; }
    }
}
