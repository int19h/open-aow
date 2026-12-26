using Aow.Rtl;

namespace Aow.Formats;

/// <summary>
/// Game files the current thread did not read. The list holds set files, image libraries and
/// dictionaries. A later save load names them instead of calling the save corrupt. The list is
/// per thread, the same way the file log is.
/// </summary>
public static class GameReadFailures
{
    private static readonly AsyncLocal<List<string>?> s_names = new();

    public static bool Any => s_names.Value is { Count: > 0 };

    /// <summary>True when a recorded name is a set file. Unit checks stay quiet while this is true.</summary>
    public static bool HoldsSetFile
        => s_names.Value?.Exists(name => name.EndsWith(".pfs", comparisonType: StringComparison.OrdinalIgnoreCase)) == true;

    public static string Text => s_names.Value is null ? "" : string.Join(", ", values: s_names.Value);

    public static void Clear() => Names().Clear();

    /// <summary>
    /// Drops set files recorded for an earlier load. Image libraries and dictionaries stay, because
    /// the engine reads them once, before the set.
    /// </summary>
    public static void ClearSetFiles()
        => Names().RemoveAll(name => name.EndsWith(".pfs", comparisonType: StringComparison.OrdinalIgnoreCase));

    /// <summary>True when <paramref name="fileName"/> is a save, an e-mail file or a player library.</summary>
    public static bool IsPlayerFile(string fileName)
        => fileName.Split(['\\', '/'], options: StringSplitOptions.RemoveEmptyEntries)
            .Any(part => part.Equals("Save", comparisonType: StringComparison.OrdinalIgnoreCase)
                || part.Equals("EmailIn", comparisonType: StringComparison.OrdinalIgnoreCase)
                || part.Equals("EmailOut", comparisonType: StringComparison.OrdinalIgnoreCase)
                || part.Equals("User", comparisonType: StringComparison.OrdinalIgnoreCase));

    /// <summary>Records <paramref name="fileName"/> once and writes one log line.</summary>
    public static void Note(string fileName, string reason)
    {
        string name = fileName.Replace('/', '\\');
        List<string> names = Names();
        if (names.Exists(known => string.Equals(known, name, comparisonType: StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        names.Add(name);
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

    private static List<string> Names() => s_names.Value ??= [];
}
