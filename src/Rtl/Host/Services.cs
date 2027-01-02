using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Aow.Rtl.Host;

public interface IRtlHost
{
    IFileSystem Files { get; }
    IDialogService Dialogs { get; }
    IClock Clock { get; }
    ISettingsStore Settings { get; }
    string ExecutableName { get; }
    string GameRoot { get; }

    ILoggerFactory LoggerFactory => NullLoggerFactory.Instance;

    /// <summary>
    /// Whether the game names the documents it writes with the own extensions (own-formats.md
    /// 4.2). The desktop and headless hosts do. A host that replays the original game's scripts
    /// against its frames writes the original extensions.
    /// </summary>
    bool WritesOwnExtensions => true;

    /// <summary>
    /// Whether the player can open the folders the game writes. A desktop host can, and its
    /// messages name the full path. An iOS player sees one folder in the Files app and no full path. An Android player
    /// reaches the folders over USB, unless the device has no shared storage.
    /// </summary>
    bool PlayerSeesFiles => true;

    /// <summary>
    /// Whether the saved games this host writes are compressed (own-formats.md 2.1). A phone and a
    /// tablet do it for the room. A desktop writes open JSON, which a player reads and edits.
    /// </summary>
    bool CompressesSaves => false;

    // A host without a desktop refuses the request.
    IShellService Shell => RefusingShell.Instance;

    IClipboardService Clipboard => EmptyClipboard.Instance;
}

/// <summary>The text clipboard used by the original edit control.</summary>
public interface IClipboardService
{
    string Text { get; }
}

public sealed class EmptyClipboard : IClipboardService
{
    public static EmptyClipboard Instance { get; } = new();

    public string Text => "";
}

public sealed class MemoryClipboard : IClipboardService
{
    public string Text { get; set; } = "";
}

/// <summary>The desktop around the game, where the original called ShellExecute.</summary>
public interface IShellService
{
    /// <summary>Opens the address in the user's default browser.</summary>
    void OpenUrl(string url);
}

public sealed class RefusingShell : IShellService
{
    public static RefusingShell Instance { get; } = new();

    public void OpenUrl(string url) => throw new InvalidOperationException($"No shell service opens {url}");
}

/// <summary>Records each request and opens nothing, for headless runs, fixtures and tests.</summary>
public sealed class RecordingShell : IShellService
{
    public List<string> Urls { get; } = [];

    public void OpenUrl(string url) => Urls.Add(url);
}

public readonly record struct DialogRequest(string Text, string Caption, int Flags, int DefaultResult);

public interface IDialogService
{
    int Show(DialogRequest request);
}

public interface ISettingsStore
{
    object? Read(string key);
    void Write(string key, object value);

    // The host path of a settings file that is there and was not read, once. The player gets a message about it.
    string? TakeUnreadFile() => null;

    // Whether the values of the settings file are unknown in this run, because the file was not read.
    bool IsFileUnread => false;

    // A settings file that was read and refused, with the host path of its copy, once. The player gets a message about it.
    (string File, string Copy)? TakeRefusedFile() => null;

    // No saved language. The file is missing, damaged, or it never stored one. A store that keeps values only in memory answers false.
    bool HasNoSavedLanguage => false;
}

public sealed class MemorySettingsStore : ISettingsStore
{
    private readonly Dictionary<string, object> _values = [with(StringComparer.OrdinalIgnoreCase)];

    public object? Read(string key) => _values.GetValueOrDefault(key);
    public void Write(string key, object value) => _values[key] = value;
}
