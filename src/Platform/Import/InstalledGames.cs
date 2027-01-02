using System.Runtime.Versioning;
using System.Security;
using Microsoft.Win32;

namespace Aow.Platform.Import;

/// <summary>A folder that a store or the original game names. It is a suggestion, and the check for the game files decides.</summary>
internal readonly record struct InstalledGame(string Source, string Folder);

/// <summary>The place of one text in the registry of Windows.</summary>
/// <param name="IsMachine">The computer (HKLM) or the user (HKCU).</param>
/// <param name="Is32Bit">The view of a 32-bit program, which is the part WOW6432Node on a 64-bit Windows.</param>
/// <param name="Key">The key below the hive.</param>
/// <param name="Name">The name of the value.</param>
internal readonly record struct RegistryText(bool IsMachine, bool Is32Bit, string Key, string Name);

/// <summary>Reads the registry. A test puts its own values here.</summary>
internal interface IRegistryReader
{
    /// <summary>The text, or null without the key, the value or the right to read it.</summary>
    string? Read(RegistryText text);
}

/// <summary>The registry of this computer. Each key opens for reading alone.</summary>
[SupportedOSPlatform("windows")]
internal sealed class WindowsRegistry : IRegistryReader
{
    public string? Read(RegistryText text)
    {
        try
        {
            using RegistryKey hive = RegistryKey.OpenBaseKey(text.IsMachine ? RegistryHive.LocalMachine : RegistryHive.CurrentUser, view: text.Is32Bit ? RegistryView.Registry32 : RegistryView.Registry64);
            using RegistryKey? key = hive.OpenSubKey(text.Key, writable: false);
            return key?.GetValue(text.Name) as string;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException)
        {
            return null;
        }
    }
}

/// <summary>
/// The installed copies of Age of Wonders that this computer names, in the order of docs/specs/platform.md section 7.
/// Nothing is written anywhere.
/// </summary>
/// <param name="registry">The registry, or null on a system without one.</param>
/// <param name="steamFolders">The folders where Steam itself can be, apart from those that the registry names.</param>
internal sealed class InstalledGames(IRegistryReader? registry, IReadOnlyList<string> steamFolders)
{
    // GOG has one product for this game, in its catalog and in the installer. The bundle that held it has no installer of its own.
    private const string GogKey = @"SOFTWARE\GOG.com\Games\1207658883";
    private const string SteamApplication = "61500";
    private const string SteamUninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App " + SteamApplication;
    private const string SteamKey = @"SOFTWARE\Valve\Steam";
    private const string OriginalKey = @"SOFTWARE\Triumph Studios\Age of Wonders\General";

    // Steam on Linux: the links that it makes, its own place, the package of Debian, the Flatpak and the Snap.
    private static readonly string[] s_linuxSteamFolders =
    [
        ".steam/steam",
        ".steam/root",
        ".local/share/Steam",
        ".steam/debian-installation",
        ".var/app/com.valvesoftware.Steam/.local/share/Steam",
        ".var/app/com.valvesoftware.Steam/data/Steam",
        "snap/steam/common/.local/share/Steam",
    ];

    internal IRegistryReader? Registry { get; } = registry;

    /// <summary>The copies of this computer. Steam has no Age of Wonders for macOS, and GOG has none either, so a Mac names none.</summary>
    public static InstalledGames OfThisComputer()
        => OperatingSystem.IsWindows() ? new(new WindowsRegistry(), steamFolders: [])
            : OperatingSystem.IsLinux() ? new(registry: null, steamFolders: LinuxSteamFolders(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)))
            : new(registry: null, steamFolders: []);

    internal static IReadOnlyList<string> LinuxSteamFolders(string home) => [.. s_linuxSteamFolders.Select(folder => Path.Combine(home, folder))];

    public IEnumerable<InstalledGame> Find()
        => Named().Where(static game => Path.IsPathFullyQualified(game.Folder) && Directory.Exists(game.Folder)).Distinct();

    private IEnumerable<InstalledGame> Named()
    {
        if (Read(isMachine: true, is32Bit: true, key: GogKey, name: "path") is { } gog)
        {
            yield return new("GOG", Folder: gog);
        }

        foreach (bool is32Bit in (bool[])[false, true])
        {
            if (Read(isMachine: true, is32Bit: is32Bit, key: SteamUninstallKey, name: "InstallLocation") is { } steam)
            {
                yield return new("Steam", Folder: steam);
            }
        }

        string?[] named = [Read(isMachine: true, is32Bit: true, key: SteamKey, name: "InstallPath"), Read(isMachine: false, is32Bit: false, key: SteamKey, name: "SteamPath")];
        foreach (string folder in named.OfType<string>().Concat(steamFolders))
        {
            foreach (string game in SteamLibraries.GameFolders(folder, application: SteamApplication))
            {
                yield return new("Steam", Folder: game);
            }
        }

        if (Read(isMachine: false, is32Bit: false, key: OriginalKey, name: "Root Directory") is { } original)
        {
            yield return new("the original game", Folder: original);
        }
    }

    private string? Read(bool isMachine, bool is32Bit, string key, string name)
        => Registry?.Read(new(isMachine, Is32Bit: is32Bit, Key: key, Name: name)) is { } text ? Folder(text) : null;

    // Setup programs write a folder in several ways: in quotes, with a separator at the end, with a variable such as %ProgramFiles%.
    private static string? Folder(string text)
    {
        string folder = Environment.ExpandEnvironmentVariables(text.Trim().Trim('"').Trim());
        return Path.IsPathFullyQualified(folder) && !folder.Contains('\0') ? Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) : null;
    }
}
