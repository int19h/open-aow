using System.IO.Compression;
using Aow.Formats;
using Aow.Formats.Original;
using Aow.Game.Saves;
using Aow.Rtl;

namespace Aow.Platform.Import;

/// <summary>
/// Unpacks the game files from what a player has: GOG's Windows installer, or a zip file of an
/// installed game. A system without a desktop needs this, because nothing else puts the files into
/// the application's storage.
/// </summary>
public static class GameDataImporter
{
    private const string ReplacedSuffix = ".replaced";
    private const string ReimportSuffix = ".reimport";
    private const long MaximumTotalLength = 4L << 30;

    // The port does not run or read the original's program files.
    private static readonly string[] s_programExtensions = [".exe", ".dll", ".dpl", ".cmd", ".bat"];

    private static readonly EnumerationOptions s_anyCase = new() { MatchCasing = MatchCasing.CaseInsensitive, MatchType = MatchType.Simple };

    /// <summary>The sentence of the last start that refused the copy. A successful check clears it.</summary>
    public static string? LastRefusal { get; private set; }

    /// <summary>True when the folder holds the files that the game cannot start without, in any letter case.</summary>
    public static bool HoldsGame(string folder)
        => Directory.Exists(folder)
            && Directory.EnumerateDirectories(folder, searchPattern: "Release", enumerationOptions: s_anyCase).Any(release => Directory.EnumerateFiles(release, searchPattern: "Release.hss", enumerationOptions: s_anyCase).Any())
            && Directory.EnumerateDirectories(folder, searchPattern: "Scenario", enumerationOptions: s_anyCase).Any(scenario => Directory.EnumerateDirectories(scenario, searchPattern: "Custom", enumerationOptions: s_anyCase).Any());

    /// <summary>
    /// True when the folder holds the game, for the start of the application. An import that ended between
    /// its last two steps left the earlier game under another name, and this puts it back first.
    /// </summary>
    public static bool FindGame(string folder)
    {
        string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        try
        {
            Restore(root, replaced: root + ReplacedSuffix);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // The next import tries again and reports the error.
        }

        return CanStart(root);
    }

    /// <summary>True when <see cref="FindGame"/> accepts <paramref name="folder"/> for a start.</summary>
    public static bool ReadyToPlay(string folder) => FindGame(folder);

    /// <summary>
    /// True when <paramref name="folder"/> is the game the mobile start runs. The letter case of the
    /// two folders follows <see cref="HoldsGame"/>, and <c>Release.hss</c> has to be a scenario set
    /// the reader accepts. A start that failed on the game data leaves a sibling mark, and this
    /// returns false while that mark is there.
    /// </summary>
    public static bool CanStart(string folder)
    {
        LastRefusal = null;
        string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        if (File.Exists(root + ReimportSuffix))
        {
            return false;
        }

        if (!Directory.Exists(root))
        {
            HostLog.Information(RtlHost.Logger, text: "No game files yet");
            return false;
        }

        IReadOnlyList<string> missing = GameContent.Missing(root);
        if (missing.Count > 0)
        {
            LastRefusal = ImportScreenText.Incomplete;
            HostLog.Error(RtlHost.Logger, text: "The copy of the game is not complete. Missing: " + string.Join(", ", values: missing));
            return false;
        }

        // A missing campaign map does not stop the start. The log names it, and the rest of the game plays.
        IReadOnlyList<string> maps = GameContent.MissingCampaignMaps(root);
        if (maps.Count > 0)
        {
            HostLog.Error(RtlHost.Logger, text: "Missing campaign maps: " + string.Join(", ", values: maps));
        }

        return ReleaseReads(root);
    }

    /// <summary>
    /// What the phone does next. A failure that names a player file, and an out of memory failure,
    /// keep the plain stop. Every other failure asks for the game again. With no failure, a mark
    /// opens the screen that says the files are damaged, a missing name says the copy is not
    /// complete, and a folder with no game opens the ordinary screen.
    /// </summary>
    public static MobileStart Next(string gameFolder, string playerFolder, Exception? failure = null)
    {
        if (failure is not null)
        {
            if (!IsGameDataFailure(failure, playerFolder: playerFolder))
            {
                return MobileStart.Play;
            }

            try
            {
                OfferAgain(gameFolder);
            }
            catch (Exception write) when (write is IOException or UnauthorizedAccessException)
            {
                HostLog.HostError(RtlHost.Logger, error: write, location: "GameDataImporter.OfferAgain");
            }

            return MobileStart.ImportDamaged;
        }

        return TakeImportOffer(gameFolder)
            ? MobileStart.ImportAfterDamage
            : FindGame(gameFolder)
                ? MobileStart.Play
                : Directory.Exists(gameFolder) && LastRefusal is not null ? MobileStart.ImportIncomplete : MobileStart.Import;
    }

    /// <summary>
    /// Asks for the game again on the next start. The mark is a sibling of <paramref name="folder"/>.
    /// The folder itself and the player's saves stay as they are.
    /// </summary>
    public static void OfferAgain(string folder)
    {
        string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        File.WriteAllText(root + ReimportSuffix, contents: "");
    }

    /// <summary>
    /// True when the next start asks for the game again. A file in <paramref name="playerFolder"/>,
    /// a path that names Save, EmailIn, EmailOut or User, and an out of memory failure do not.
    /// A failure that names no file does.
    /// </summary>
    public static bool IsGameDataFailure(Exception error, string playerFolder)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
        {
            if (current is OutOfMemoryException || NamesPlayerFile(current, playerFolder))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>True when <paramref name="error"/> or an inner exception names a game file.</summary>
    public static bool NamesGameFile(Exception error, string playerFolder)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
        {
            if (HasNamedGameFile(current, playerFolder))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasNamedGameFile(Exception error, string playerFolder)
    {
        string? path = error switch
        {
            GameFileErrorException named => named.Record.Path,
            ConversionException conversion => conversion.Diagnostic.File,
            _ => null,
        };
        return path is { Length: > 0 } && !NamesPlayerFile(error, playerFolder);
    }

    private static bool NamesPlayerFile(Exception error, string playerFolder)
    {
        if (error is GameFileErrorException fileError && string.Equals(fileError.Record.Layer, "user", comparisonType: StringComparison.Ordinal))
        {
            return true;
        }

        string? path = error switch
        {
            GameFileErrorException named => named.Record.Path,
            ConversionException conversion => conversion.Diagnostic.File,
            _ => null,
        };
        return path is { Length: > 0 } && (LiesUnder(path, folder: playerFolder) || HasPlayerSegment(path));
    }

    private static bool LiesUnder(string path, string folder)
    {
        if (folder.Length == 0)
        {
            return false;
        }

        char separator = Path.DirectorySeparatorChar;
        string root = folder.TrimEnd(separator);
        string candidate = path.Replace('\\', separator).Replace('/', separator);
        StringComparison comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return string.Equals(candidate, root, comparisonType: comparison)
            || candidate.StartsWith(root + separator, comparisonType: comparison);
    }

    private static bool HasPlayerSegment(string path)
    {
        foreach (string part in path.Split(['\\', '/'], options: StringSplitOptions.RemoveEmptyEntries))
        {
            if (part.Equals("Save", comparisonType: StringComparison.OrdinalIgnoreCase)
                || part.Equals("EmailIn", comparisonType: StringComparison.OrdinalIgnoreCase)
                || part.Equals("EmailOut", comparisonType: StringComparison.OrdinalIgnoreCase)
                || part.Equals("User", comparisonType: StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// True when <paramref name="folder"/> has the import offer. The screen that opens because of
    /// the offer calls this, and the offer is then gone. A delete that fails still counts, so the
    /// screen opens, and the mark that stays asks again on a later start.
    /// </summary>
    public static bool TakeImportOffer(string folder)
    {
        string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        string mark = root + ReimportSuffix;
        if (!File.Exists(mark))
        {
            return false;
        }

        try
        {
            File.Delete(mark);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // The screen still opens. The mark that stays asks again on a later start.
        }

        return true;
    }

    /// <summary>
    /// Unpacks the game from <paramref name="source"/> into <paramref name="folder"/>, which this creates or
    /// replaces. The folder appears only when every file is complete. Until then an earlier one stays as it is.
    /// </summary>
    /// <exception cref="GameImportException">The source holds no game, or a file of it is damaged or does not fit.</exception>
    public static void Import(Stream source, string folder, IProgress<GameImportProgress>? progress = null, CancellationToken cancellation = default)
    {
        string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        string unfinished = root + ".unfinished", replaced = root + ReplacedSuffix;
        try
        {
            // A run that ended in the middle of an import leaves these.
            Remove(unfinished);
            Restore(root, replaced);
            using (Archive archive = Open(source))
            {
                Unpack(archive.Files, folder: unfinished, progress, cancellation);
            }

            List<string> missing = [.. GameContent.Missing(unfinished), .. GameContent.MissingCampaignMaps(unfinished)];
            if (missing.Count > 0)
            {
                HostLog.Error(RtlHost.Logger, text: "The copy of the game is not complete. Missing: " + string.Join(", ", values: missing));
                throw new GameImportException(ImportScreenText.Incomplete);
            }

            RequireRelease(unfinished);
            if (Directory.Exists(root))
            {
                Directory.Move(root, destDirName: replaced);
            }

            Directory.Move(unfinished, destDirName: root);
            Remove(replaced);
            try
            {
                File.Delete(root + ReimportSuffix);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // The game is in place. The next start asks again when the mark stays.
            }
        }
        catch (Exception error) when (error is InvalidDataException or EndOfStreamException)
        {
            RemoveQuietly(unfinished);
            throw new GameImportException("The file is damaged or not complete. Download or copy it again.", innerException: error);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            RemoveQuietly(unfinished);
            throw new GameImportException($"The game files cannot be written. The device needs about 400 MB of free space.\n\n{error.Message}", innerException: error);
        }
        catch
        {
            RemoveQuietly(unfinished);
            throw;
        }
    }

    // The two names HoldsGame already resolved. This reads that one file and no other.
    private static string? ReleasePath(string folder)
    {
        string? release = Directory.EnumerateDirectories(folder, searchPattern: "Release", enumerationOptions: s_anyCase).FirstOrDefault();
        return release is null ? null : Directory.EnumerateFiles(release, searchPattern: "Release.hss", enumerationOptions: s_anyCase).FirstOrDefault();
    }

    private static bool ReleaseReads(string folder)
    {
        try
        {
            RequireRelease(folder);
            return true;
        }
        catch (Exception error) when (error is GameImportException or IOException or UnauthorizedAccessException)
        {
            LastRefusal = error is GameImportException import ? import.Message : ImportScreenText.DamagedCopy;
            string detail = error.InnerException is { } inner ? " " + inner.GetType().Name + ": " + inner.Message : "";
            HostLog.Error(RtlHost.Logger, text: "Release.hss was refused (" + error.GetType().Name + "): " + error.Message + detail);
            return false;
        }
    }

    private static void RequireRelease(string folder)
    {
        if (GameContent.Missing(folder).Count > 0)
        {
            throw new GameImportException(ImportScreenText.Incomplete);
        }

        string? path = ReleasePath(folder) ?? throw new GameImportException(ImportScreenText.Incomplete);
        FileProfile? profile = FileProfile.Find("scenario-set");
        if (profile is null)
        {
            HostLog.Error(RtlHost.Logger, text: "Release.hss was not judged damaged (InvalidOperationException): The scenario-set profile is missing.");
            return;
        }

        try
        {
            byte[] file = File.ReadAllBytes(path);
            _ = GameFiles.Import(file, profile: profile, kind: "scenario-set", fileName: "Release.hss");
        }
        catch (Exception error) when (IsDamaged(error))
        {
            throw new GameImportException(ImportScreenText.DamagedCopy, innerException: error);
        }
        catch (Exception error)
        {
            HostLog.Error(RtlHost.Logger, text: "Release.hss was not judged damaged (" + error.GetType().Name + "): " + error.Message);
        }
    }

    private static bool IsDamaged(Exception error)
        => error is FileNotFoundException or DirectoryNotFoundException or EndOfStreamException
            || (error is ConversionException conversion
                && conversion.Diagnostic.Code is Codes.Truncated or Codes.Checksum or Codes.Corrupt or Codes.Compression or Codes.Layout);

    private static Archive Open(Stream source)
    {
        Span<byte> magic = stackalloc byte[2];
        source.Position = 0;
        int length = source.ReadAtLeast(magic, minimumBytes: magic.Length, throwOnEndOfStream: false);
        source.Position = 0;
        if (length == magic.Length && magic.SequenceEqual("MZ"u8))
        {
            return new Archive(GogInstaller.Read(source), owner: null);
        }

        if (length == magic.Length && magic.SequenceEqual("PK"u8))
        {
            ZipArchive zip = new(source, mode: ZipArchiveMode.Read, leaveOpen: true);
            try
            {
                return new Archive(ZippedGame.Read(zip), owner: zip);
            }
            catch
            {
                zip.Dispose();
                throw;
            }
        }

        throw new GameImportException("This file is neither GOG's Age of Wonders installer nor a zip file.");
    }

    private static void Unpack(IReadOnlyList<GameArchiveFile> archiveFiles, string folder, IProgress<GameImportProgress>? progress, CancellationToken cancellation)
    {
        Dictionary<string, string> folders = [with(StringComparer.OrdinalIgnoreCase)];
        (GameArchiveFile File, string Path)[] files = [.. archiveFiles
            .Where(file => !s_programExtensions.Contains(Path.GetExtension(file.Path), comparer: StringComparer.OrdinalIgnoreCase))
            .Select(file => (file, HostPath(file.Path, folders)))];
        HashSet<string> names = [with(StringComparer.OrdinalIgnoreCase)];
        long totalLength = 0;
        foreach ((GameArchiveFile file, string path) in files)
        {
            totalLength += file.Length;
            if (!names.Add(path) || file.Length < 0 || totalLength is < 0 or > MaximumTotalLength)
            {
                throw new InvalidDataException($"The archive holds {file.Path} twice, or more data than the game has.");
            }
        }

        _ = Directory.CreateDirectory(folder);
        long writtenLength = 0;
        progress?.Report(new GameImportProgress(writtenLength, TotalBytes: totalLength));
        foreach ((GameArchiveFile file, string path) in files)
        {
            cancellation.ThrowIfCancellationRequested();
            string target = Path.Combine(folder, path);
            _ = Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            using (FileStream output = new(target, mode: FileMode.CreateNew, access: FileAccess.Write))
            {
                file.CopyTo(output);
            }

            writtenLength += file.Length;
            progress?.Report(new GameImportProgress(writtenLength, TotalBytes: totalLength));
        }
    }

    // A name from an archive never leads out of the folder that it is unpacked into. The archive comes
    // from a system that ignores the letter case, so the first spelling of a folder serves for all.
    private static string HostPath(string path, Dictionary<string, string> folders)
    {
        string[] parts = path.Split('/');
        if (parts.Any(part => part.Length == 0 || part.Trim(' ', '.').Length == 0 || part.AsSpan().ContainsAny(":\\\0")))
        {
            throw new InvalidDataException($"The archive holds a file with a wrong name: {path}");
        }

        string folder = "";
        foreach (string part in parts[..^1])
        {
            string wanted = Path.Combine(folder, part);
            if (!folders.TryGetValue(wanted, out string? known))
            {
                folders.Add(wanted, value: wanted);
                known = wanted;
            }

            folder = known;
        }

        return Path.Combine(folder, parts[^1]);
    }

    private static void Restore(string root, string replaced)
    {
        if (!Directory.Exists(replaced))
        {
            return;
        }

        // The application can have made an empty folder for the game since then.
        if (!Directory.Exists(root) || (!HoldsGame(root) && HoldsGame(replaced)))
        {
            Remove(root);
            Directory.Move(replaced, destDirName: root);
        }

        Remove(replaced);
    }

    private static void Remove(string folder)
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // The first error is the one to report.
    private static void RemoveQuietly(string folder)
    {
        try
        {
            Remove(folder);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
        }
    }

    private sealed class Archive(IReadOnlyList<GameArchiveFile> files, IDisposable? owner) : IDisposable
    {
        public IReadOnlyList<GameArchiveFile> Files { get; } = files;

        public void Dispose() => owner?.Dispose();
    }
}
