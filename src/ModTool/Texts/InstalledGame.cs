using Aow.Formats;
using Aow.Game;
using Aow.Game.Saves;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Platform;
using Aow.Rtl;
using Aow.Rtl.Host;
using Aow.Rtl.Localize;

namespace Aow.ModTool.Texts;

/// <summary>
/// Collects the texts of the installed game of the person who runs the tool. The game itself starts for it, without a
/// window and without sound, and each text that it looks up is noted with its place. So the places are those of the game.
/// </summary>
internal static class InstalledGame
{
    /// <param name="includesAddedMaps">Whether the texts of maps that did not come with the game belong to the export.</param>
    /// <param name="progress">Receives a line for each map, because the export takes about a minute.</param>
    public static LanguageFolder Export(string gameFolder, string tag, bool includesAddedMaps, TextWriter progress)
    {
        string root = Path.GetFullPath(gameFolder);
        if (!Directory.Exists(root))
        {
            throw new ToolException($"The folder {root} does not exist.");
        }

        Dictionary<string, IReadOnlyList<MldEntry>> dictionaries = Dictionaries(root);
        return dictionaries.Count == 0
            ? throw new ToolException($"The folder {root} has no dictionary of the original game in its folder Dict.")
            : LanguageExport.From(GameTexts.Collect(dictionaries, asked: AskedTexts(root, progress), codeNames: CodeTexts.Read(), includesAddedMaps: includesAddedMaps), tag: tag);
    }

    // The names of the files have other letter cases in some copies of the game.
    internal static Dictionary<string, IReadOnlyList<MldEntry>> Dictionaries(string root)
    {
        Dictionary<string, IReadOnlyList<MldEntry>> dictionaries = [];
        string? folder = Directory.EnumerateDirectories(root).FirstOrDefault(path => Path.GetFileName(path).Equals("Dict", comparisonType: StringComparison.OrdinalIgnoreCase));
        foreach (string domain in folder is null ? [] : GameTexts.Domains)
        {
            if (Directory.EnumerateFiles(folder!).FirstOrDefault(path => Path.GetFileName(path).Equals($"{domain}.mld", comparisonType: StringComparison.OrdinalIgnoreCase)) is { } path)
            {
                using FileStream stream = File.OpenRead(path);
                MldDictionary dictionary = new();
                dictionary.Read(stream);
                dictionaries.Add(domain, value: dictionary.Entries);
            }
        }

        return dictionaries;
    }

    // The game runs in English with a user folder of its own, so a language folder of the player does not matter.
    private static IReadOnlyCollection<AskedText> AskedTexts(string root, TextWriter progress)
    {
        DirectoryInfo userFolder = Directory.CreateTempSubdirectory("openaow-aowmod-");
        try
        {
            RtlHost.InstallHost(new QuietHost(root, files: new LayeredFileSystem(root, userDirectory: userFolder.FullName)));
            using TextRecorder recorder = new();
            using MainForm form = MainForm.Create(new HeadlessDisplayHost(userFolder.FullName) { CaptureWhen = static () => false }, mute: true, audioOutput: false);
            ReadStories(form.UI.Engine, paths: Stories(root), recorder: recorder, progress: progress);
            return recorder.Texts;
        }
        finally
        {
            userFolder.Delete(recursive: true);
        }
    }

    /// <summary>The files of the campaigns and the maps, in a fixed order.</summary>
    internal static IReadOnlyList<string> Stories(string root)
    {
        string? folder = Directory.EnumerateDirectories(root).FirstOrDefault(path => Path.GetFileName(path).Equals("Scenario", comparisonType: StringComparison.OrdinalIgnoreCase));
        return folder is null ? [] : [.. Directory.EnumerateFiles(folder, searchPattern: "*", searchOption: SearchOption.AllDirectories)
            .Where(path => IsCampaign(path) || Path.GetExtension(path).ToLowerInvariant() is ".hsm" or ".csm")
            .OrderBy(path => path, comparer: StringComparer.OrdinalIgnoreCase).ThenBy(path => path, comparer: StringComparer.Ordinal)];
    }

    /// <summary>Reads campaigns and maps, which looks up their texts. Some texts of the maps are in no dictionary.</summary>
    internal static void ReadStories(GameEngine engine, IReadOnlyList<string> paths, TextRecorder recorder, TextWriter progress)
    {
        for (int i = 0; i < paths.Count; i++)
        {
            string path = paths[i];
            progress.WriteLine($"{i + 1} of {paths.Count}: {Path.GetFileName(path)}");
            recorder.Map = Path.GetFileName(path);
            if (Failure(engine, path) is { } reason)
            {
                // One damaged map of the player does not stop the export.
                progress.WriteLine($"The file {path} was not read, and a text that only this file has is not in the export. {reason}");
            }
        }

        recorder.Map = null;
    }

    private static bool IsCampaign(string path) => Path.GetExtension(path).Equals(".cam", comparisonType: StringComparison.OrdinalIgnoreCase);

    private static string? Failure(GameEngine engine, string path)
    {
        try
        {
            if (IsCampaign(path))
            {
                (WorldMapCampaign? campaign, FileLogRecord? record) = engine.TryReadCampaign(path, tree: FileBoundary.OpenOrRaise(path, profile: GameProfile.Campaign), dropped: []);
                campaign?.Dispose();
                return campaign is null ? $"{record}" : null;
            }

            // A map closes only as the map of the game. The next one and the end of the game do that.
            (GameMap? map, FileLogRecord? mapRecord) = engine.LoadHsm(path, edit: false, progress: null, profile: GameProfile.WorldMap, dropped: []);
            return map is null ? $"{mapRecord}" : null;
        }
        catch (Exception error) when (error is GameFileErrorException or ConversionException or IOException or UnauthorizedAccessException)
        {
            return error.Message;
        }
    }

    private sealed class QuietHost : IRtlHost, IDialogService, IClock
    {
        public QuietHost(string root, LayeredFileSystem files)
        {
            Files = files;
            GameRoot = root;
            ExecutableName = files.ExpandPath(Path.Combine(root, "AoW.exe"));
            const string settings = @"\Software\Triumph Studios\Age of Wonders\";
            Settings.Write($@"{settings}General\Skip Intro", value: true);
            Settings.Write($@"{settings}Sound\Music Enabled", value: false);
            Settings.Write($@"{settings}Sound\Sound Effects Enabled", value: false);
            Settings.Write($@"{settings}Video\Display Mode", value: 0);
        }

        public IFileSystem Files { get; }
        public IDialogService Dialogs => this;
        public IClock Clock => this;
        public ISettingsStore Settings { get; } = new MemorySettingsStore();
        public string ExecutableName { get; }
        public string GameRoot { get; }
        public DateTime Now => new(year: 2_000, month: 1, day: 1, hour: 0, minute: 0, second: 0, kind: DateTimeKind.Utc);
        public uint TickCount => 0;
        public double ElapsedMilliseconds => 0;

        public void WaitMilliseconds(int milliseconds) => ArgumentOutOfRangeException.ThrowIfNegative(milliseconds);

        public int Show(DialogRequest request) => request.DefaultResult;
    }
}
