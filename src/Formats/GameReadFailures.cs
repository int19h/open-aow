using Aow.Rtl;

namespace Aow.Formats;

/// <summary>
/// Set files the current thread did not read. A later save load names them instead of calling the
/// save corrupt. The list is per thread, the same way the file log is.
/// </summary>
public static class GameReadFailures
{
    private static readonly AsyncLocal<List<string>?> s_names = new();

    public static bool Any => s_names.Value is { Count: > 0 };

    public static string Text => s_names.Value is null ? "" : string.Join(", ", values: s_names.Value);

    public static void Clear() => Names().Clear();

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

    private static List<string> Names() => s_names.Value ??= [];
}
