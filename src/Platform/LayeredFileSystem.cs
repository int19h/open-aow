using System.Runtime.InteropServices;
using Aow.Game.Saves;
using Aow.Rtl;
using Aow.Rtl.Host;

namespace Aow.Platform;

/// <summary>
/// The install is a snapshot. All mutations target the user layer. A user path is resolved
/// live. Two names that differ only in case have one winner, the ordinal-first entry, including
/// an exact spelling of the other name. A lookup and a listing pick that same name. The extra
/// listing runs only for a directory that can hold both spellings. The user layer's listings
/// are not cached. A delete of a file of the installed game makes an empty marker file with the
/// same relative path in the reserved folder <see cref="DeletedFolderName"/> of the user layer.
/// Without a user file of that name, a marker hides the installed file from every lookup and
/// listing. A user file always wins over a marker. With one folder for both layers there are no
/// markers and a delete is a delete. The reserved folder is in no listing and no game path enters it.
/// </summary>
public sealed class LayeredFileSystem : IFileSystem
{
    /// <summary>The reserved folder of the user layer that holds the markers of deleted installed files.</summary>
    public const string DeletedFolderName = ".openaow-deleted";

    // The folder of the languages (docs/specs/texts.md).
    private const string LanguageFolder = "Text";

    private readonly Dictionary<string, string> _rootTree = [with(HostNameComparer.OrdinalIgnoreCase)];
    private string _current = "";
    private string? _currentExternal;
    private readonly string[] _userOnly;
    private readonly string _canonicalGameRoot;
    private readonly string _canonicalUserDirectory;
    private readonly HashSet<string> _notedLines = [];

    public LayeredFileSystem(string gameRoot, string userDirectory, IEnumerable<string>? userOnlyDirectories = null)
    {
        _userOnly = userOnlyDirectories?.Select(path => path.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar)).ToArray() ?? [];
        GameRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(gameRoot));
        UserDirectory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(userDirectory));
        // Separation uses the canonical forms. Later work keeps the stored spellings.
        _canonicalGameRoot = CanonicalRoot(GameRoot);
        _canonicalUserDirectory = CanonicalRoot(UserDirectory);
        RejectLink(GameRoot);
        if (!Directory.Exists(GameRoot))
        {
            throw new DirectoryNotFoundException(GameRoot);
        }

        if (AreNested(_canonicalGameRoot, _canonicalUserDirectory))
        {
            throw new ArgumentException("The two layers must be separate directories or the same directory.");
        }

        Snapshot(GameRoot, relative: "");
        EnsureDirectory(UserDirectory);
    }

    /// <summary>Whether the two folders share no file. A game root that is only read needs that.</summary>
    internal static bool AreSeparate(string gameRoot, string userDirectory)
    {
        string canonicalGameRoot = CanonicalRoot(Path.TrimEndingDirectorySeparator(Path.GetFullPath(gameRoot)));
        string canonicalUserDirectory = CanonicalRoot(Path.TrimEndingDirectorySeparator(Path.GetFullPath(userDirectory)));
        return !Same(canonicalGameRoot, canonicalUserDirectory) && !AreNested(canonicalGameRoot, canonicalUserDirectory);
    }

    private static bool AreNested(string canonicalGameRoot, string canonicalUserDirectory)
        => !Same(canonicalGameRoot, canonicalUserDirectory)
            && (Within(canonicalGameRoot, child: canonicalUserDirectory) || Within(canonicalUserDirectory, child: canonicalGameRoot));

    private static string CanonicalRoot(string path)
    {
        try
        {
            return Path.TrimEndingDirectorySeparator(PhysicalFileSystem.Canonical(path, followFinalLink: false));
        }
        catch (Exception error) when (PhysicalFileSystem.IsCanonicalFailure(error))
        {
            return path;
        }
    }

    public string GameRoot { get; }
    public string UserDirectory { get; }
    public string VirtualDrive => OperatingSystem.IsWindows() ? Path.GetPathRoot(GameRoot)![..2] : "C:";
    public string CurrentDirectory => _currentExternal ?? PublicPath(_current);

    private string PublicPath(string relative) => OperatingSystem.IsWindows() ? Path.Combine(GameRoot, relative) : $"{VirtualDrive}\\{relative.Replace(Path.DirectorySeparatorChar, '\\')}";

    private static bool Same(string left, string right)
        => string.Equals(PhysicalFileSystem.FormC(left), PhysicalFileSystem.FormC(right), comparisonType: StringComparison.OrdinalIgnoreCase);

    private static StringComparison HostComparison => OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private static bool SameHost(string left, string right)
        => string.Equals(PhysicalFileSystem.FormC(left), PhysicalFileSystem.FormC(right), comparisonType: HostComparison);

    private static bool Within(string parent, string child)
    {
        string foldedParent = PhysicalFileSystem.FormC(Path.TrimEndingDirectorySeparator(parent)) + Path.DirectorySeparatorChar;
        return PhysicalFileSystem.FormC(child).StartsWith(foldedParent, comparisonType: StringComparison.OrdinalIgnoreCase);
    }

    private static bool WithinHost(string parent, string child)
    {
        string foldedParent = PhysicalFileSystem.FormC(Path.TrimEndingDirectorySeparator(parent)) + Path.DirectorySeparatorChar;
        return PhysicalFileSystem.FormC(child).StartsWith(foldedParent, comparisonType: HostComparison);
    }

    // A link inside a layer is refused, and so is a layer root that is itself a link.
    // An ancestor of the root is the operating system's layout. On macOS and on
    // iOS, /var is a link to /private/var, and a layer under /var/folders or
    // /var/mobile/Containers is a normal directory.
    private static void RejectLink(string path)
    {
        if (IsLink(path))
        {
            throw new UnauthorizedAccessException(LinkRefusal(path));
        }
    }

    private static string LinkRefusal(string path) => $"Links are outside the virtual drive: {path}";

    // Windows reads the reparse bit with GetFileAttributesW. That one call
    // returns the bit of the name itself, including a dangling link, and it
    // does not throw. A missing name comes back invalid and is not a link. A
    // dangling junction keeps the bit. Unix reads LinkTarget and does not call
    // GetAttributes. File.GetAttributes throws for a missing name, and a caught
    // throw is still a gameplay fault, so this path does not call it.
    // File.GetAttributes on Unix checks the group and throws OverflowException
    // for a root-owned directory on the iOS simulator, so this path stays off
    // that call too.
    private static bool IsLink(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            uint attributes = GetFileAttributesW(path);
            return attributes != 0xFFFF_FFFF && (attributes & 0b0100_0000_0000) != 0;
        }

        try
        {
            return new DirectoryInfo(path).LinkTarget is not null || new FileInfo(path).LinkTarget is not null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or OverflowException)
        {
            return false;
        }
    }

    private void EnsureDirectory(string path)
    {
        // An existing user root needs nothing above it. Android does not let an application look at
        // every ancestor of its own folder, and an ancestor that cannot be read counts as absent.
        if (SameHost(path, UserDirectory) && !IsLink(path) && Directory.Exists(path))
        {
            return;
        }

        string? parent = Path.GetDirectoryName(path);
        if (parent is not null)
        {
            EnsureDirectory(parent);
        }

        if (IsLink(path))
        {
            if (LiesInLayer(path))
            {
                RejectLink(path);
            }

            return;
        }

        if (Directory.Exists(path))
        {
            return;
        }

        _ = Directory.CreateDirectory(path);
    }

    private bool LiesInLayer(string path)
        => SameHost(path, GameRoot) || WithinHost(GameRoot, child: path)
            || SameHost(path, UserDirectory) || WithinHost(UserDirectory, child: path);

    // A folder or a file that the host refuses to read is missing from a list, and this line says why. A name that vanished
    // while it was listed is no refusal. Each path and reason comes once.
    internal void NoteRefusal(string path, Exception error)
    {
        if (error is not (FileNotFoundException or DirectoryNotFoundException) && !(error is ArgumentOutOfRangeException && IsGone(path)))
        {
            NoteRefusal(path, reason: error.Message);
        }
    }

    private void NoteRefusal(string path, string reason)
    {
        // Most messages of the host name the path, and then it is the folder or the file that the host refused.
        string text = new[] { path, GameRoot, UserDirectory }.Any(known => reason.Contains(known, comparisonType: StringComparison.Ordinal)) ? reason : $"{path}: {reason}";
        NoteOnce($"A folder or a file cannot be read, and the game goes on without it. {text}");
    }

    private void NoteOnce(string line)
    {
        lock (_notedLines)
        {
            if (!_notedLines.Add(line))
            {
                return;
            }
        }

        HostLog.Warning(RtlHost.Logger, text: line);
    }

    // Linux can hold both names. The game sees one of them, and the player sees two in the folder.
    private void NoteIgnoredTwin(string used, string ignored)
        => NoteOnce($"Two names differ only in the letter case. The game uses {used} and ignores {ignored}.");

    // The entries that the game sees, with a line for each other one.
    private IReadOnlyList<string> EntriesWithoutTwins(string directory)
    {
        string[] entries = Directory.GetFileSystemEntries(directory);
        IReadOnlyList<string> kept = OrdinalFirstEntries(entries);
        foreach (string ignored in kept.Count == entries.Length ? [] : entries.Except(kept))
        {
            NoteIgnoredTwin(kept.First(entry => Same(Path.GetFileName(entry), Path.GetFileName(ignored))), ignored);
        }

        return kept;
    }

    // The stamp of a deleted file is not a valid file time, and the error is the same for a file that is still there.
    private static bool IsGone(string path)
    {
        try
        {
            return !Path.Exists(path);
        }
        catch (Exception error) when (PhysicalFileSystem.IsCanonicalFailure(error))
        {
            return false;
        }
    }

    // The host lists the name and does not find it. It vanished, or the folder allows a list and nothing more.
    private void NoteMissing(string path)
    {
        try
        {
            _ = File.GetAttributes(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or OverflowException)
        {
            NoteRefusal(path, error);
        }
    }

    private void Snapshot(string directory, string relative)
    {
        _rootTree[relative] = directory;
        foreach (string entry in Directory.EnumerateFileSystemEntries(directory).Order(StringComparer.Ordinal))
        {
            if (IsLink(entry))
            {
                NoteRefusal(entry, reason: LinkRefusal(entry));
                continue;
            }

            string key = Path.Combine(relative, Path.GetFileName(entry));
            if (_userOnly.Any(userPath => Same(userPath, key)) || (relative.Length == 0 && IsReserved(Path.GetFileName(entry))))
            {
                continue;
            }

            // The game starts without a language. Any other folder of the game is needed.
            bool isLanguage = Same(key.Split(Path.DirectorySeparatorChar)[0], LanguageFolder);
            if (!_rootTree.TryAdd(key, entry))
            {
                if (isLanguage)
                {
                    NoteIgnoredTwin(used: _rootTree[key], ignored: entry);
                    continue;
                }

                throw new IOException($"Ambiguous install name: {key}");
            }

            if (Directory.Exists(entry))
            {
                try
                {
                    Snapshot(entry, relative: key);
                }
                catch (Exception error) when (isLanguage && PhysicalFileSystem.IsCanonicalFailure(error))
                {
                    NoteRefusal(entry, error);
                }
            }
        }
    }

    // A fully qualified path that already lies inside a stored root spelling
    // skips the link walk. A game-root remainder takes the install snapshot
    // spelling. A name the snapshot does not hold keeps the given spelling, so
    // a link stays in the path. The user directory lists its remainder live,
    // and a link stops that listing. Any other fully qualified path is
    // followed only until it matches a canonical root. The unconsumed parts
    // then take the listed spelling in the same way. A relative path stays
    // lexical. The longer canonical root wins. When the two roots have the
    // same length, the user root wins.
    private string AdoptExternal(string path)
    {
        if (!Path.IsPathFullyQualified(path))
        {
            return path;
        }

        string full;
        try
        {
            full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        }
        catch (Exception error) when (PhysicalFileSystem.IsCanonicalFailure(error))
        {
            return path;
        }

        if (SameHost(full, GameRoot) || WithinHost(GameRoot, child: full))
        {
            return StoredGamePath(full);
        }

        if (SameHost(full, UserDirectory) || WithinHost(UserDirectory, child: full))
        {
            return ListInside(UserDirectory, full);
        }

        bool userFirst = _canonicalUserDirectory.Length >= _canonicalGameRoot.Length;
        string? adopted;
        try
        {
            adopted = userFirst
                ? PhysicalFileSystem.CanonicalUntilRoot(full, firstCanonical: _canonicalUserDirectory, firstStored: UserDirectory, secondCanonical: _canonicalGameRoot, secondStored: GameRoot)
                : PhysicalFileSystem.CanonicalUntilRoot(full, firstCanonical: _canonicalGameRoot, firstStored: GameRoot, secondCanonical: _canonicalUserDirectory, secondStored: UserDirectory);
        }
        catch (Exception error) when (PhysicalFileSystem.IsCanonicalFailure(error))
        {
            return path;
        }

        return adopted ?? path;
    }

    // An explicitly named host path outside both layers is a read-only input. A relative path
    // after SetCurrentDirectory on such a directory resolves there as well.
    private string? External(string path)
    {
        try
        {
            string host = path.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
            if (host.All(IsSeparator))
            {
                return null;
            }
            if (host.Length >= 2 && host[1] == ':' && host.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Length == 2 && Same(host[..2], VirtualDrive))
            {
                return null;
            }
            bool underExternalCurrent = false;
            if (!OperatingSystem.IsWindows() && host.Length >= 2 && host[1] == ':' && !Same(host[..2], VirtualDrive))
            {
                return host;
            }
            string full;
            if (Path.IsPathFullyQualified(host))
            {
                full = Path.GetFullPath(host);
            }
            else if (_currentExternal is not null)
            {
                full = Path.GetFullPath(host, basePath: _currentExternal);
                underExternalCurrent = true;
            }
            else
            {
                return null;
            }

            full = AdoptExternal(Path.TrimEndingDirectorySeparator(full));
            bool insideLayers = SameHost(full, GameRoot) || WithinHost(GameRoot, child: full)
                || SameHost(full, UserDirectory) || WithinHost(UserDirectory, child: full);
            bool foreignDrive = full.Length >= 2 && full[1] == ':' && !Same(full[..2], VirtualDrive);
            return !insideLayers && (underExternalCurrent || foreignDrive || HasHostLocation(full)) ? full : null;
        }
        catch (Exception error) when (PhysicalFileSystem.IsCanonicalFailure(error))
        {
            return null;
        }
    }

    private static bool HasHostLocation(string full)
    {
        if (File.Exists(full) || Directory.Exists(full))
        {
            return true;
        }
        string? directory = Path.GetDirectoryName(full);
        while (directory is not null)
        {
            if (Directory.Exists(directory))
            {
                return Path.GetPathRoot(directory) != directory;
            }
            directory = Path.GetDirectoryName(directory);
        }
        return false;
    }

    private static string ListInside(string stored, string full)
    {
        try
        {
            return PhysicalFileSystem.ListedWithin(stored, path: full);
        }
        catch (Exception error) when (PhysicalFileSystem.IsCanonicalFailure(error))
        {
            return full;
        }
    }

    // The install snapshot already holds the listed spelling of the game root.
    // A path lexically inside that root takes the snapshot spelling of each
    // part the snapshot holds. A name it does not hold keeps the given
    // spelling, so a link stays in the path for the layer walk. A form C
    // length change falls back to a live listing, and that listing stops at a
    // link.
    private string StoredGamePath(string full)
    {
        if (SameHost(full, GameRoot))
        {
            return GameRoot;
        }

        if (!LengthStable(GameRoot, full) || full.Length <= GameRoot.Length || !IsSeparator(full[GameRoot.Length]))
        {
            return ListInside(GameRoot, full);
        }

        string relative = full[(GameRoot.Length + 1)..];
        string? stored = _rootTree.GetValueOrDefault(relative);
        if (stored is not null)
        {
            return stored;
        }

        string[] parts = relative.Split(Path.DirectorySeparatorChar, options: StringSplitOptions.RemoveEmptyEntries);
        string prefix = "";
        string storedFull = GameRoot;
        for (int partIndex = 0; partIndex < parts.Length; partIndex++)
        {
            string next = prefix.Length == 0 ? parts[partIndex] : Path.Combine(prefix, parts[partIndex]);
            string? found = _rootTree.GetValueOrDefault(next);
            if (found is null)
            {
                for (int j = partIndex; j < parts.Length; j++)
                {
                    storedFull = Path.Combine(storedFull, parts[j]);
                }

                return storedFull;
            }

            storedFull = found;
            prefix = found.Length > GameRoot.Length ? found[(GameRoot.Length + 1)..] : "";
        }

        return storedFull;
    }

    private static bool LengthStable(string root, string full)
        => PhysicalFileSystem.FormC(root).Length == root.Length && PhysicalFileSystem.FormC(full).Length == full.Length;

    private static bool IsSeparator(char value) => value == Path.DirectorySeparatorChar || value == Path.AltDirectorySeparatorChar;

    private string Relative(string path)
    {
        path = path.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
        path = AdoptExternal(path);
        if (SameHost(path, GameRoot))
        {
            return "";
        }

        if (WithinHost(GameRoot, child: path))
        {
            path = path[(GameRoot.Length + 1)..];
        }
        else if (SameHost(path, UserDirectory))
        {
            return "";
        }
        else if (WithinHost(UserDirectory, child: path))
        {
            path = path[(UserDirectory.Length + 1)..];
        }
        else if (path.Length >= 2 && path[1] == ':')
        {
            if (!Same(path[..2], VirtualDrive))
            {
                throw new UnauthorizedAccessException("Unknown virtual drive.");
            }

            path = path[2..].TrimStart(Path.DirectorySeparatorChar);
        }
        else
        {
            path = Path.IsPathRooted(path) ? path.TrimStart(Path.DirectorySeparatorChar) : Path.Combine(_current, path);
        }

        List<string> parts = [];
        foreach (string part in path.Split(Path.DirectorySeparatorChar, options: StringSplitOptions.RemoveEmptyEntries))
        {
            if (part == ".")
            {
                continue;
            }

            // Entering the reserved folder is refused even when a later dot-dot leaves it again.
            if (parts.Count == 0 && IsReserved(part))
            {
                throw new ArgumentException("The reserved folder is outside the virtual drive.");
            }

            if (part == "..")
            {
                if (parts.Count > 0)
                {
                    parts.RemoveAt(parts.Count - 1);
                }

                continue;
            }
            if (part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || part.Contains(':'))
            {
                throw new ArgumentException("Invalid path component.");
            }

            parts.Add(part);
        }
        return Path.Combine([.. parts]);
    }

    // A malformed component or a foreign drive is a missing name. The query callers want the
    // failure value, the same answer Win32 gave, and they do not want the exception.
    private bool TryRelative(string path, out string relative)
    {
        try
        {
            relative = Relative(path);
            return true;
        }
        catch (Exception error) when (error is ArgumentException or UnauthorizedAccessException)
        {
            relative = "";
            return false;
        }
    }

    private static Exception OpenRefusal(string path, FileOpenMode mode)
    {
        bool writing = mode == FileOpenMode.Create || ((int)mode & 0b11) != 0;
        return writing
            ? new IOException($"The name cannot be written: {path}")
            : new FileNotFoundException($"No such file: {path}", fileName: path);
    }

    public string ExpandPath(string path)
        => External(path) is not { } external
            ? PublicPath(Relative(path))
            : OperatingSystem.IsWindows() && external.Length >= 2 && external[1] == ':'
                && !Same(external[..2], VirtualDrive) && !File.Exists(external) && !Directory.Exists(external)
                ? throw new UnauthorizedAccessException("Unknown virtual drive.")
                : external;

    public string ExtractRelativePath(string baseFile, string destination)
    {
        // SysUtils: an empty base has no drive and no path, so the destination comes back unchanged.
        // A name this service refuses comes back unchanged too.
        if (baseFile.Length == 0)
        {
            return destination;
        }

        string? externalBase = External(baseFile);
        string? externalDestination = External(destination);
        if (externalBase is not null || externalDestination is not null)
        {
            if (externalBase is null || externalDestination is null)
            {
                return destination;
            }
            bool directoryBase = baseFile.EndsWith('\\') || baseFile.EndsWith('/');
            string parent = directoryBase ? externalBase : Path.GetDirectoryName(externalBase) ?? externalBase;
            return Path.GetRelativePath(parent, path: externalDestination).Replace(Path.DirectorySeparatorChar, '\\');
        }

        if (!TryRelative(baseFile, relative: out string baseRelative) || !TryRelative(destination, relative: out string destinationRelative))
        {
            return destination;
        }

        static bool DirectoryPath(string path) => path.EndsWith('\\') || path.EndsWith('/');
        string[] first = baseRelative.Split(Path.DirectorySeparatorChar, options: StringSplitOptions.RemoveEmptyEntries);
        string[] second = destinationRelative.Split(Path.DirectorySeparatorChar, options: StringSplitOptions.RemoveEmptyEntries);
        int baseCount = DirectoryPath(baseFile) ? first.Length : Math.Max(0, first.Length - 1);
        int destinationCount = DirectoryPath(destination) ? second.Length : Math.Max(0, second.Length - 1);
        int common = 0;
        while (common < baseCount && common < destinationCount && Same(first[common], second[common]))
        {
            common++;
        }

        IEnumerable<string> parts = Enumerable.Repeat("..", count: baseCount - common).Concat(second.Skip(common).Take(destinationCount - common));
        if (!DirectoryPath(destination) && second.Length > 0)
        {
            parts = parts.Append(second[^1]);
        }

        string result = string.Join("\\", values: parts);
        return DirectoryPath(destination) && result.Length > 0 ? $"{result}\\" : result;
    }

    public bool SetCurrentDirectory(string path)
    {
        if (External(path) is { } external)
        {
            if (!Directory.Exists(external))
            {
                return false;
            }
            _currentExternal = external;
            _current = "";
            return true;
        }

        if (!TryRelative(path, out string relative))
        {
            return false;
        }

        try
        {
            string? found = ReadLocation(relative);
            if (found is null || !Directory.Exists(found))
            {
                return false;
            }

            _current = relative;
            _currentExternal = null;
            return true;
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException or UnauthorizedAccessException or OverflowException)
        {
            return false;
        }
    }

    // Each part is the ordinal-first spelling. A case-sensitive directory is listed even after an
    // exact hit, so the other twin cannot win by being the spelling the caller typed.
    private string? UserLocation(string relative)
    {
        string location = UserDirectory;
        foreach (string part in relative.Split(Path.DirectorySeparatorChar, options: StringSplitOptions.RemoveEmptyEntries))
        {
            string? match = ExistingPart(location, part: part);
            if (match is null)
            {
                return null;
            }

            RejectLink(match);
            location = match;
        }

        return location;
    }

    private static string? ExistingPart(string directory, string part)
    {
        if (!Directory.Exists(directory))
        {
            return null;
        }

        string exact = Path.Combine(directory, part);
        if (IsLink(exact))
        {
            return exact;
        }

        bool exactExists = File.Exists(exact) || Directory.Exists(exact);
        bool caseSensitive = DirectoryCanHoldCaseTwins(directory);
        IEnumerable<string?> names = caseSensitive || !exactExists
            ? Directory.EnumerateFileSystemEntries(directory).Select(Path.GetFileName)
            : [];
        string? found = ChooseExistingName(caseSensitive: caseSensitive, part: part, exactExists: exactExists, listedNames: names);
        return found is null ? null : Path.Combine(directory, found);
    }

    // The ordinal-first name when two spellings can exist. An exact hit on a case-insensitive
    // directory is that spelling, and the directory is not listed.
    private static string? ChooseExistingName(bool caseSensitive, string part, bool exactExists, IEnumerable<string?> listedNames)
        => exactExists && !caseSensitive
            ? part
            : OrdinalFirstMatch(listedNames, part: part) ?? (exactExists ? part : null);

    // Windows asks the directory whether it can hold two spellings. A case-insensitive Windows
    // directory keeps the caller's spelling. Every other host lists the directory and takes the
    // stored name, on a case-sensitive volume and on a case-insensitive one. The operating system
    // is not a guess about the volume. The answer is not cached, so a later change is seen on
    // the next lookup. A failed Windows query is treated as able to hold twins, so the
    // ordinal-first rule still holds.
    private static bool DirectoryCanHoldCaseTwins(string directory)
        => !OperatingSystem.IsWindows() || WindowsDirectoryIsCaseSensitive(directory);

    private static bool WindowsDirectoryIsCaseSensitive(string directory)
    {
        IntPtr handle = CreateFileW(directory, dwDesiredAccess: 0x8000_0000, dwShareMode: 7, lpSecurityAttributes: 0, dwCreationDisposition: 3, dwFlagsAndAttributes: 0x0200_0000, hTemplateFile: 0);
        if (handle == IntPtr.Zero || handle == new IntPtr(-1))
        {
            return true;
        }

        try
        {
            return !GetFileInformationByHandleEx(handle, fileInformationClass: 23, fileInformation: out CaseSensitiveDirectory info, bufferSize: (uint)Marshal.SizeOf<CaseSensitiveDirectory>())
                || (info.Flags & 1) != 0;
        }
        finally
        {
            _ = CloseHandle(handle);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CaseSensitiveDirectory
    {
        public uint Flags;
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "CreateFileW")]
    private static extern IntPtr CreateFileW(string fileName, uint dwDesiredAccess, uint dwShareMode, nint lpSecurityAttributes, uint dwCreationDisposition, uint dwFlagsAndAttributes, nint hTemplateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetFileInformationByHandleEx(IntPtr handle, int fileInformationClass, out CaseSensitiveDirectory fileInformation, uint bufferSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "GetFileAttributesW")]
    private static extern uint GetFileAttributesW(string fileName);

    // The ordinal-first of the names that match part, ignoring case. "B.txt" wins over "b.txt".
    private static string? OrdinalFirstMatch(IEnumerable<string?> names, string part)
        => names.Order(StringComparer.Ordinal).FirstOrDefault(name => name is not null && Same(name, part));

    // One path per case-insensitive file name. The ordinal-first path wins. A later twin is skipped.
    private static IReadOnlyList<string> OrdinalFirstEntries(IEnumerable<string> entries)
    {
        HashSet<string> seen = [with(HostNameComparer.OrdinalIgnoreCase)];
        List<string> kept = [];
        foreach (string entry in entries.Order(StringComparer.Ordinal))
        {
            if (seen.Add(Path.GetFileName(entry)))
            {
                kept.Add(entry);
            }
        }

        return kept;
    }

    // One walk resolves every part. An ancestor that is a file blocks the name. A missing part
    // falls through to the game-root snapshot. Repeating the walk for each ancestor gives the
    // same answer and is not done here.
    private string? ReadLocation(string relative)
    {
        string[] parts = relative.Split(Path.DirectorySeparatorChar, options: StringSplitOptions.RemoveEmptyEntries);
        string location = UserDirectory;
        for (int partIndex = 0; partIndex < parts.Length; partIndex++)
        {
            string? match = ExistingPart(location, part: parts[partIndex]);
            if (match is null)
            {
                return InstalledLocation(relative);
            }

            RejectLink(match);
            if (!Directory.Exists(match))
            {
                return partIndex == parts.Length - 1 ? match : null;
            }

            location = match;
        }

        return location;
    }

    private string WriteLocation(string relative)
    {
        string location = UserDirectory;
        foreach (string part in relative.Split(Path.DirectorySeparatorChar, options: StringSplitOptions.RemoveEmptyEntries))
        {
            string? match = ExistingPart(location, part: part);
            location = match ?? Path.Combine(location, part);
            if (match is not null)
            {
                RejectLink(match);
            }
        }
        return location;
    }

    // Windows drops trailing dots and spaces of a name, so those spellings reach the same folder.
    private static bool IsReserved(string name)
        => Same(OperatingSystem.IsWindows() ? name.TrimEnd(' ', '.') : name, DeletedFolderName);

    // With one folder for both layers there is no installed layer to hide, so there are no markers.
    private bool UsesMarkers => !SameHost(GameRoot, UserDirectory);

    private string MarkerRoot => Path.Combine(UserDirectory, DeletedFolderName);

    // The installed place of a name, or null when it is missing or a marker hides it. A marker hides a
    // file only. A marker with the name of an installed folder has no effect.
    private string? InstalledLocation(string relative)
    {
        if (!UsesMarkers)
        {
            return null;
        }

        string? installed = _rootTree.GetValueOrDefault(relative);
        return installed is not null && IsMarked(relative) && !Directory.Exists(installed) ? null : installed;
    }

    // The installed file of a name whatever a marker says, or null.
    private string? InstalledFile(string relative)
    {
        if (!UsesMarkers || relative.Length == 0)
        {
            return null;
        }

        string? installed = _rootTree.GetValueOrDefault(relative);
        return installed is not null && File.Exists(installed) ? installed : null;
    }

    // The marker of a name is found like a user file, part by part, and the ordinal-first entry of
    // names that differ only in case is the one that counts. A marker that is a folder, a link or
    // cannot be read counts as no marker.
    private bool IsMarked(string relative)
    {
        if (!UsesMarkers || relative.Length == 0)
        {
            return false;
        }

        try
        {
            string? location = MarkerDirectory(relative.Split(Path.DirectorySeparatorChar, options: StringSplitOptions.RemoveEmptyEntries));
            return location is not null && File.Exists(location);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or OverflowException or ArgumentException)
        {
            return false;
        }
    }

    // The place of the marker path with these parts, or null when a part is missing or is a link.
    private string? MarkerDirectory(string[] parts)
    {
        string location = MarkerRoot;
        if (!Directory.Exists(location) || IsLink(location))
        {
            return null;
        }

        foreach (string part in parts)
        {
            string? match = ExistingPart(location, part: part);
            if (match is null || IsLink(match))
            {
                return null;
            }

            location = match;
        }

        return location;
    }

    // The marker files of one installed directory, by name. A name with two spellings has one entry,
    // the ordinal-first one, as in a listing of the user layer.
    private HashSet<string> MarkedNames(string directoryRelative)
    {
        HashSet<string> names = [with(HostNameComparer.OrdinalIgnoreCase)];
        if (!UsesMarkers)
        {
            return names;
        }

        try
        {
            string? directory = MarkerDirectory(directoryRelative.Split(Path.DirectorySeparatorChar, options: StringSplitOptions.RemoveEmptyEntries));
            if (directory is null || !Directory.Exists(directory))
            {
                return names;
            }

            foreach (string entry in OrdinalFirstEntries(Directory.EnumerateFileSystemEntries(directory)))
            {
                if (!IsLink(entry) && File.Exists(entry))
                {
                    _ = names.Add(Path.GetFileName(entry));
                }
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or OverflowException or ArgumentException)
        {
            names.Clear();
        }

        return names;
    }

    // Makes the empty marker file of an installed file, in the spelling the install stores. A marker that
    // exists already is success. The folders of the marker path are made when they are missing.
    private void CreateMarker(string installed)
    {
        string[] parts = Path.GetRelativePath(GameRoot, path: installed).Split(Path.DirectorySeparatorChar, options: StringSplitOptions.RemoveEmptyEntries);
        string location = MarkerRoot;
        EnsureDirectory(location);
        for (int partIndex = 0; partIndex < parts.Length; partIndex++)
        {
            string? match = ExistingPart(location, part: parts[partIndex]);
            if (match is not null)
            {
                RejectLink(match);
            }

            location = match ?? Path.Combine(location, parts[partIndex]);
            if (partIndex < parts.Length - 1 && !Directory.Exists(location))
            {
                _ = Directory.CreateDirectory(location);
            }
        }

        if (File.Exists(location))
        {
            return;
        }

        try
        {
            using FileStream marker = new(location, mode: FileMode.CreateNew, access: FileAccess.Write, share: FileShare.None);
        }
        catch (IOException) when (File.Exists(location))
        {
            // Another process made the same marker first.
        }
    }

    // A write of an unknown virtual drive keeps UnauthorizedAccessException. The host check
    // and the file verification require that exception. A read of the same drive, and a
    // malformed component, use the refusal below.
    private bool TryOpenName(string path, FileOpenMode mode, out string relative)
    {
        try
        {
            relative = Relative(path);
            return true;
        }
        catch (UnauthorizedAccessException) when (mode == FileOpenMode.Create || ((int)mode & 0b11) != 0)
        {
            throw;
        }
        catch (Exception error) when (error is ArgumentException or UnauthorizedAccessException)
        {
            relative = "";
            return false;
        }
    }

    public Stream Open(string path, FileOpenMode mode)
    {
        if (External(path) is { } external)
        {
            bool writing = mode == FileOpenMode.Create || ((int)mode & 0b11) != 0;
            if (writing)
            {
                string message = external.Length >= 2 && external[1] == ':' && !Same(external[..2], VirtualDrive)
                    ? "Unknown virtual drive."
                    : $"External paths are read-only: {path}";
                throw new UnauthorizedAccessException(message);
            }
            try
            {
                return new FileStream(external, mode: FileMode.Open, access: FileAccess.Read, share: FileShare.Read);
            }
            catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
            {
                throw new FileNotFoundException($"No such file: {path}", fileName: path, innerException: error);
            }
        }

        if (!TryOpenName(path, mode: mode, relative: out string relative))
        {
            throw OpenRefusal(path, mode);
        }

        bool create = mode == FileOpenMode.Create;
        FileAccess access = create ? FileAccess.ReadWrite : ((int)mode & 0b11) switch { 0 => FileAccess.Read, 1 => FileAccess.Write, 2 => FileAccess.ReadWrite, _ => throw new ArgumentException("Invalid open mode.") };
        string target;
        try
        {
            if (access == FileAccess.Read)
            {
                target = ReadLocation(relative) ?? throw new FileNotFoundException(path);
            }
            else
            {
                target = WriteLocation(relative);
                RefuseFileAbove(relative, path: path);
                RefuseFolderAt(relative, path: path);
                EnsureDirectory(Path.GetDirectoryName(target)!);
                if (!create && !File.Exists(target))
                {
                    CopyInstalledFile(ReadLocation(relative) ?? throw new FileNotFoundException(path), destination: target);
                }
            }
        }
        catch (OverflowException error)
        {
            throw new IOException(error.Message, innerException: error);
        }
        return new FileStream(target, mode: create ? FileMode.Create : FileMode.Open, access,
            share: ((int)mode & 0xF0) == (int)FileOpenMode.ShareDenyWrite ? FileShare.Read : FileShare.ReadWrite);
    }

    public bool FileExists(string path)
    {
        if (External(path) is { } external)
        {
            return File.Exists(external);
        }

        if (!TryRelative(path, out string relative))
        {
            return false;
        }

        try
        {
            return ReadLocation(relative) is { } found && File.Exists(found);
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException or UnauthorizedAccessException or OverflowException)
        {
            NoteRefusal(Path.Combine(UserDirectory, relative), error);
            return false;
        }
    }

    public bool DirectoryExists(string path)
    {
        if (External(path) is { } external)
        {
            return Directory.Exists(external);
        }

        if (!TryRelative(path, out string relative))
        {
            return false;
        }

        try
        {
            return ReadLocation(relative) is { } found && Directory.Exists(found);
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException or UnauthorizedAccessException or OverflowException)
        {
            NoteRefusal(Path.Combine(UserDirectory, relative), error);
            return false;
        }
    }

    public NamePresence PresenceOf(string path)
    {
        try
        {
            return External(path) is { } external ? PhysicalFileSystem.HostPresence(external)
                : TryRelative(path, out string relative) && ReadLocation(relative) is { } found ? PhysicalFileSystem.HostPresence(found)
                : NamePresence.Free;
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            // The name vanished while it was looked up.
            return NamePresence.Free;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or OverflowException)
        {
            NoteRefusal(path, error);
            return NamePresence.Unreadable;
        }
    }

    public bool IsExternalPath(string path) => External(path) is not null;

    private void RefuseExternal(string path)
    {
        if (IsExternalPath(path))
        {
            throw new UnauthorizedAccessException($"External paths are read-only: {path}");
        }
    }

    // A new entry of the user folder never hides an entry of the other kind that the caller sees. The host itself
    // refuses that inside one folder, and these two tests give the same answer for a name of the installed game. A
    // file is refused at the name of a folder. A folder is refused at the name of a file, and so is every folder
    // that a new name needs above it. A file that a marker hides is gone, so its name is free.
    private void RefuseFolderAt(string relative, string path)
    {
        if (ReadLocation(relative) is { } found && Directory.Exists(found))
        {
            throw new UnauthorizedAccessException($"The name belongs to a folder: {path}");
        }
    }

    private void RefuseFileAbove(string relative, string path)
    {
        for (string? folder = Path.GetDirectoryName(relative); !string.IsNullOrEmpty(folder); folder = Path.GetDirectoryName(folder))
        {
            RefuseFileAt(folder, path: path);
        }
    }

    private void RefuseFileAt(string relative, string path)
    {
        if (ReadLocation(relative) is { } found && File.Exists(found))
        {
            throw new IOException($"The name of a folder belongs to a file: {path}");
        }
    }

    private bool Mutate(Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or OverflowException)
        {
            HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
            return false;
        }
    }

    // The marker comes first and the user file second, so a crash between the two steps leaves the
    // user file visible and never a half-deleted name. A name that no layer shows is missing, and a
    // delete of it fails like any delete of a missing file. A file that only the user folder holds
    // gets no marker, because there is no installed file to hide.
    private void DeleteVisible(string relative, string path)
    {
        string userFile = WriteLocation(relative);
        bool userExists = File.Exists(userFile);
        string? installed = InstalledFile(relative);
        bool marked = installed is not null && IsMarked(relative);
        if (!userExists && (installed is null || marked))
        {
            throw new FileNotFoundException(path);
        }

        if (installed is not null && !marked)
        {
            CreateMarker(installed);
        }

        if (userExists)
        {
            File.Delete(userFile);
        }
    }

    public bool DeleteFile(string path) => Mutate(() =>
    {
        RefuseExternal(path);
        DeleteVisible(Relative(path), path: path);
    });

    /// <summary>
    /// Deletes the user-layer file and plants no marker, so an installed file of the same name is visible again.
    /// A file that is already gone is deleted. A missing folder raises the host's own error. A link is refused.
    /// </summary>
    public void DeleteOwnCopy(string path)
    {
        RefuseExternal(path);
        string relative = Relative(path);
        string parentRelative = Path.GetDirectoryName(relative) ?? "";
        string parentLocation = parentRelative.Length == 0 ? UserDirectory : WriteLocation(parentRelative);
        if (!Directory.Exists(parentLocation))
        {
            _ = Directory.GetFiles(parentLocation);
        }

        string userFile = WriteLocation(relative);
        if (!File.Exists(userFile))
        {
            return;
        }

        File.Delete(userFile);
    }

    /// <summary>The game path of the player's Save folder. A missing folder is still that folder.</summary>
    public string? SaveFolder => UserFolder(Path.Combine(UserDirectory, "Save"));

    // A rename onto a name that any layer shows fails and changes nothing. A name that a marker hides is
    // free, and a rename that changes only the case of a name is allowed. The old name is found like
    // a delete finds it. A file of the user folder is moved, with the time of its last change. When an
    // installed file has the old name too, the marker is made first and the user file is moved second,
    // so a crash between the steps leaves the old name visible through the user file and loses no
    // name. A failed move leaves the marker with no effect, the user file at the old name, and no file at
    // the new name. A file of the install only is copied to a temporary beside the new name, the
    // temporary is moved to the new name, and the marker comes last. A failed copy leaves no file at the
    // new name and no temporary, and a crash between the steps leaves both names. A rename that changes
    // only the case of an installed name copies the file and makes no marker, because the copy is the
    // user file of that name.
    public bool RenameFile(string source, string target) => Mutate(() =>
    {
        RefuseExternal(source);
        RefuseExternal(target);
        string sourceRelative = Relative(source);
        string targetRelative = Relative(target);
        bool sameName = Same(sourceRelative, targetRelative);
        if (!sameName && ReadLocation(targetRelative) is not null)
        {
            throw new IOException($"The new name is taken: {target}");
        }

        string userFile = WriteLocation(sourceRelative);
        bool userExists = File.Exists(userFile);
        string? installed = InstalledFile(sourceRelative);
        bool marked = installed is not null && IsMarked(sourceRelative);
        if (!userExists && (installed is null || marked))
        {
            throw new FileNotFoundException(source);
        }

        string destination = WriteLocation(targetRelative);
        RefuseFileAbove(targetRelative, path: target);
        EnsureDirectory(Path.GetDirectoryName(destination)!);
        if (userExists)
        {
            if (installed is not null && !marked && !sameName)
            {
                CreateMarker(installed);
            }

            MoveUserFile(userFile, destination, sameName: sameName);
            return;
        }

        CopyInstalledFile(installed!, destination);
        if (!sameName)
        {
            CreateMarker(installed!);
        }
    });

    // A Unix host moves a file by a hard link to the new name and then removes the old name. A move that fails
    // after the link leaves both names, so the new name, which was free before, is removed again.
    private static void MoveUserFile(string userFile, string destination, bool sameName)
    {
        bool destinationWasFree = !sameName && !File.Exists(destination);
        try
        {
            File.Move(userFile, destFileName: destination);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            if (destinationWasFree && File.Exists(userFile) && File.Exists(destination))
            {
                try
                {
                    File.Delete(destination);
                }
                catch (Exception cleanupError) when (cleanupError is IOException or UnauthorizedAccessException)
                {
                    HostLog.FallbackAtCallSite(RtlHost.Logger, error: cleanupError);
                }
            }

            throw;
        }
    }

    // The copy lands under the new name in one move, so that name never shows half a file. The copy keeps the
    // time of last change of the installed file and is not read-only. A failure removes the temporary.
    private static void CopyInstalledFile(string installed, string destination)
    {
        string temporary = FileBoundary.TemporaryFor(destination);
        try
        {
            File.Copy(installed, destFileName: temporary, overwrite: true);
            File.SetAttributes(temporary, fileAttributes: File.GetAttributes(temporary) & ~FileAttributes.ReadOnly);
            File.SetLastWriteTimeUtc(temporary, lastWriteTimeUtc: File.GetLastWriteTimeUtc(installed));
            File.Move(temporary, destFileName: destination);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or OverflowException)
        {
            try
            {
                if (File.Exists(temporary))
                {
                    File.Delete(temporary);
                }
            }
            catch (Exception cleanupError) when (cleanupError is IOException or UnauthorizedAccessException)
            {
                HostLog.FallbackAtCallSite(RtlHost.Logger, error: cleanupError);
            }

            throw;
        }
    }

    // Both paths resolve in the user layer, so the move stays on one volume and replaces the
    // _user copy in one step. A shipped file is shadowed, never written.
    public bool ReplaceFile(string source, string target) => Mutate(() =>
    {
        RefuseExternal(source);
        RefuseExternal(target);
        string from = WriteLocation(Relative(source));
        if (!File.Exists(from))
        {
            throw new FileNotFoundException(source);
        }

        string targetRelative = Relative(target);
        string destination = WriteLocation(targetRelative);
        RefuseFileAbove(targetRelative, path: target);
        RefuseFolderAt(targetRelative, path: target);
        EnsureDirectory(Path.GetDirectoryName(destination)!);
        File.Move(from, destFileName: destination, overwrite: true);
    });

    public string Layer(string path)
    {
        if (External(path) is { } external)
        {
            return File.Exists(external) || Directory.Exists(external) ? "input" : "none";
        }

        if (!TryRelative(path, out string relative))
        {
            return "none";
        }

        try
        {
            string? found = ReadLocation(relative);
            return found is null ? "none" : SameHost(GameRoot, UserDirectory) ? "single" : WithinHost(UserDirectory, child: found) || SameHost(UserDirectory, found) ? "user" : "root";
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException or ArgumentOutOfRangeException or UnauthorizedAccessException or OverflowException)
        {
            return "none";
        }
    }

    // A name in either layer is where it is. A missing name is where a write puts it, in the user
    // layer. A name the layer refuses is the user-layer place of that name.
    public string HostPath(string path)
    {
        if (External(path) is { } external)
        {
            return external;
        }

        if (!TryRelative(path, out string relative))
        {
            return path;
        }

        try
        {
            return ReadLocation(relative) ?? WriteLocation(relative);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return relative.Length == 0 ? UserDirectory : Path.Combine(UserDirectory, relative);
        }
    }

    // The setting is a host path, or a path relative to the user directory. Adoption is
    // AdoptExternal, the same walk every other host path takes. The folder is accepted only
    // when that walk resolves it to the stored user directory or a place inside it. A link
    // the layer refuses is not a folder, and the caller shows the message. The result is
    // the game path of that folder.
    public string? UserFolder(string path)
    {
        try
        {
            string host = path.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
            if (OperatingSystem.IsWindows() && host.Length >= 2 && host[1] == ':' && !Path.IsPathFullyQualified(host))
            {
                return null;
            }

            string qualified = Path.IsPathFullyQualified(host)
                ? host
                : Path.Combine(UserDirectory, host.TrimStart(Path.DirectorySeparatorChar));
            string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(qualified));
            string adopted = AdoptExternal(full);
            string? relative = RemainderInUserDirectory(adopted);
            if (relative is null)
            {
                return null;
            }

            // A missing folder is still the folder. A refused link throws here. The reserved folder is
            // refused when the path is built below.
            _ = ReadLocation(relative);
            return PublicPath(Relative(adopted));
        }
        catch (Exception error) when (PhysicalFileSystem.IsCanonicalFailure(error))
        {
            return null;
        }
    }

    // The adopted path uses the stored spelling, so the tail after that spelling is exact.
    // A form whose length differs from the stored text is taken by parts, the same cut
    // ListedWithin uses.
    private string? RemainderInUserDirectory(string adopted)
    {
        if (!SameHost(adopted, UserDirectory) && !WithinHost(UserDirectory, child: adopted))
        {
            return null;
        }

        if (SameHost(adopted, UserDirectory))
        {
            return "";
        }

        if (adopted.Length > UserDirectory.Length
            && adopted.StartsWith(UserDirectory, comparisonType: StringComparison.Ordinal)
            && IsSeparator(adopted[UserDirectory.Length]))
        {
            return adopted[(UserDirectory.Length + 1)..];
        }

        string[] storedParts = PartsAfterRoot(UserDirectory);
        string[] adoptedParts = PartsAfterRoot(adopted);
        if (adoptedParts.Length < storedParts.Length)
        {
            return null;
        }

        string[] tail = adoptedParts[storedParts.Length..];
        return tail.Length == 0 ? "" : Path.Combine(tail);
    }

    private static string[] PartsAfterRoot(string path)
    {
        string root = Path.GetPathRoot(path) ?? "";
        return path.Length <= root.Length
            ? []
            : path[root.Length..].Split(Path.DirectorySeparatorChar, options: StringSplitOptions.RemoveEmptyEntries);
    }

    public bool CreateDirectory(string path) => !DirectoryExists(path) && Mutate(() =>
    {
        RefuseExternal(path);
        string relative = Relative(path);
        string directory = WriteLocation(relative);
        RefuseFileAbove(relative, path: path);
        RefuseFileAt(relative, path: path);
        EnsureDirectory(directory);
    });

    public bool RemoveDirectory(string path) => Mutate(() =>
    {
        RefuseExternal(path);
        string relative = Relative(path);
        if (relative.Length == 0)
        {
            throw new UnauthorizedAccessException("The virtual drive cannot be removed.");
        }

        Directory.Delete(WriteLocation(relative));
    });

    public int GetAttributes(string path)
    {
        if (External(path) is { } external)
        {
            try
            {
                return (int)File.GetAttributes(external);
            }
            catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException or UnauthorizedAccessException or OverflowException)
            {
                return -1;
            }
        }

        if (!TryRelative(path, out string relative))
        {
            return -1;
        }

        try
        {
            return ReadLocation(relative) is { } found ? (int)File.GetAttributes(found) : -1;
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException or UnauthorizedAccessException or OverflowException)
        {
            return -1;
        }
    }

    public int SetAttributes(string path, int attributes) => Mutate(() =>
    {
        RefuseExternal(path);
        File.SetAttributes(WriteLocation(Relative(path)), fileAttributes: (FileAttributes)attributes);
    }) ? 0 : -1;

    public DateTime? LastWriteTime(string path)
    {
        if (External(path) is { } external)
        {
            if (!File.Exists(external) && !Directory.Exists(external))
            {
                return null;
            }
            try
            {
                return RtlFileTime.LastWriteTime(external);
            }
            catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException or IOException or ArgumentOutOfRangeException or UnauthorizedAccessException or OverflowException)
            {
                return null;
            }
        }

        if (!TryRelative(path, out string relative))
        {
            return null;
        }

        try
        {
            return ReadLocation(relative) is { } found ? RtlFileTime.LastWriteTime(found) : null;
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException or IOException or ArgumentOutOfRangeException or UnauthorizedAccessException or OverflowException)
        {
            return null;
        }
    }

    private IEnumerable<RtlFileEntry> EnumerateExternal(string directory)
    {
        if (!Directory.Exists(directory))
        {
            return [];
        }

        string current = directory;
        try
        {
            List<RtlFileEntry> listed = [];
            foreach (string path in EntriesWithoutTwins(directory))
            {
                current = path;
                bool isDirectory = Directory.Exists(path);
                if (!isDirectory && !File.Exists(path))
                {
                    NoteMissing(path);
                    continue;
                }
                int byteCount = isDirectory ? 0 : unchecked((int)new FileInfo(path).Length);
                listed.Add(new RtlFileEntry(Path.GetFileName(path), Size: byteCount, Attribute: (int)File.GetAttributes(path), Modified: RtlFileTime.LastWriteTime(path)));
            }
            return listed.OrderBy(entry => entry.Name.ToUpperInvariant(), comparer: StringComparer.Ordinal).ThenBy(entry => entry.Name, comparer: StringComparer.Ordinal).ToArray();
        }
        catch (Exception error) when (error is IOException or ArgumentOutOfRangeException or UnauthorizedAccessException or OverflowException)
        {
            NoteRefusal(current, error);
            return [];
        }
    }

    public IEnumerable<RtlFileEntry> Enumerate(string directory)
    {
        if (External(directory) is { } external)
        {
            return EnumerateExternal(external);
        }

        if (!TryRelative(directory, out string relative) || !DirectoryExists(directory))
        {
            return [];
        }

        HashSet<string> marked = MarkedNames(relative);
        Dictionary<string, string> merged = [with(HostNameComparer.OrdinalIgnoreCase)];
        foreach (KeyValuePair<string, string> pair in SameHost(GameRoot, UserDirectory) ? [] : _rootTree)
        {
            if (pair.Key.Length > 0 && Same(Path.GetDirectoryName(pair.Key) ?? "", relative))
            {
                string name = Path.GetFileName(pair.Key);
                if (!marked.Contains(name) || Directory.Exists(pair.Value))
                {
                    merged[name] = pair.Value;
                }
            }
        }

        string? overlay;
        try
        {
            overlay = UserLocation(relative);
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException or UnauthorizedAccessException or OverflowException)
        {
            NoteRefusal(Path.Combine(UserDirectory, relative), error);
            overlay = null;
        }

        if (overlay is not null && Directory.Exists(overlay))
        {
            // The directory can vanish after the exists check. That listing is empty.
            IEnumerable<string> overlayEntries;
            try
            {
                overlayEntries = EntriesWithoutTwins(overlay);
            }
            catch (Exception error) when (error is DirectoryNotFoundException or IOException or UnauthorizedAccessException or OverflowException)
            {
                NoteRefusal(overlay, error);
                overlayEntries = [];
            }

            foreach (string entry in overlayEntries)
            {
                try
                {
                    if (relative.Length == 0 && IsReserved(Path.GetFileName(entry)))
                    {
                        continue;
                    }

                    if (IsLink(entry))
                    {
                        NoteRefusal(entry, reason: LinkRefusal(entry));
                        continue;
                    }

                    merged[Path.GetFileName(entry)] = entry;
                }
                catch (Exception error) when (error is IOException or ArgumentOutOfRangeException or UnauthorizedAccessException or OverflowException)
                {
                    // The name vanished while it was being listed. A refused link is not an entry.
                    NoteRefusal(entry, error);
                }
            }
        }

        List<RtlFileEntry> listed = [];
        foreach (string path in merged.Values)
        {
            try
            {
                bool isDirectory = Directory.Exists(path);
                if (!isDirectory && !File.Exists(path))
                {
                    NoteMissing(path);
                    continue;
                }

                int byteCount = isDirectory ? 0 : unchecked((int)new FileInfo(path).Length);
                listed.Add(new RtlFileEntry(Path.GetFileName(path), Size: byteCount, Attribute: (int)File.GetAttributes(path), Modified: RtlFileTime.LastWriteTime(path)));
            }
            catch (Exception error) when (error is IOException or ArgumentOutOfRangeException or UnauthorizedAccessException or OverflowException)
            {
                // A deleted file's stamp is not a valid file time. A refused link is not an entry. Skip that entry.
                NoteRefusal(path, error);
            }
        }

        return listed.OrderBy(entry => entry.Name.ToUpperInvariant(), comparer: StringComparer.Ordinal).ThenBy(entry => entry.Name, comparer: StringComparer.Ordinal).ToArray();
    }
}
