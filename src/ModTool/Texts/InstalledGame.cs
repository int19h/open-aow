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
        => Read(gameFolder, tag, includesAddedMaps, progress).Export;

    /// <summary>The export together with the forms as the English game shows them.</summary>
    public static (LanguageFolder Export, IReadOnlyList<ShownText> Shown) Read(string gameFolder, string tag, bool includesAddedMaps, TextWriter progress)
    {
        string root = Root(gameFolder);
        Dictionary<string, IReadOnlyList<MldEntry>> dictionaries = Dictionaries(root);
        if (dictionaries.Count == 0)
        {
            throw new ToolException($"The folder {root} has no dictionary of the original game in its folder Dict.");
        }

        // The game runs in English with a user folder of its own, so a language folder of the player does not matter.
        using TextRecorder recorder = new();
        IReadOnlyList<ShownText> shown = Start(root, language: null, body: form =>
        {
            IReadOnlyList<ShownText> firstTexts = ShownText.Of(form);
            ReadStories(form.UI.Engine, paths: Stories(root), recorder: recorder, progress: progress);
            return firstTexts;
        });
        return (LanguageExport.From(GameTexts.Collect(dictionaries, asked: recorder.Texts, codeNames: CodeTexts.Read(), codeTexts: CodeTexts.Literals(), includesAddedMaps: includesAddedMaps, plurals: CodeTexts.Plurals()), tag: tag), shown);
    }

    /// <summary>The forms as the game shows them in the language of these files.</summary>
    public static IReadOnlyList<ShownText> Forms(string gameFolder, LanguageFolder language, string tag)
        => Start(Root(gameFolder), language: (language, tag), body: ShownText.Of);

    private static string Root(string gameFolder)
    {
        string root = Path.GetFullPath(gameFolder);
        return Directory.Exists(root) ? root : throw new ToolException($"The folder {root} does not exist.");
    }

    // The names of the files have other letter cases in some copies of the game. Linux allows two names that differ only in
    // that, and the first in ordinal order counts, as in the game.
    private static string? Named(IEnumerable<string> paths, string name)
        => paths.Where(path => Path.GetFileName(path).Equals(name, comparisonType: StringComparison.OrdinalIgnoreCase)).Order(StringComparer.Ordinal).FirstOrDefault();

    internal static Dictionary<string, IReadOnlyList<MldEntry>> Dictionaries(string root)
    {
        Dictionary<string, IReadOnlyList<MldEntry>> dictionaries = [];
        string? folder = Named(Directory.EnumerateDirectories(root), name: "Dict");
        foreach (string domain in folder is null ? [] : GameTexts.Domains)
        {
            if (Named(Directory.EnumerateFiles(folder!), name: $"{domain}.mld") is { } path)
            {
                using FileStream stream = File.OpenRead(path);
                MldDictionary dictionary = new();
                dictionary.Read(stream);
                dictionaries.Add(domain, value: dictionary.Entries);
            }
        }

        return dictionaries;
    }

    // Starts the game with a user folder that goes away afterwards.
    private static T Start<T>(string root, (LanguageFolder Folder, string Tag)? language, Func<MainForm, T> body)
    {
        DirectoryInfo userFolder = Directory.CreateTempSubdirectory("openaow-aowmod-");
        try
        {
            language?.Folder.Write(Path.Combine(userFolder.FullName, "Text", language.Value.Tag));
            QuietHost host = new(root, files: new LayeredFileSystem(root, userDirectory: userFolder.FullName));
            if (language is { Tag: { } tag })
            {
                host.Settings.Write(LocalizationRuntime.LanguageTagKey, value: tag);
            }

            RtlHost.InstallHost(host);
            using MainForm form = MainForm.Create(new HeadlessDisplayHost(userFolder.FullName) { CaptureWhen = static () => false }, mute: true, audioOutput: false);
            return body(form);
        }
        finally
        {
            userFolder.Delete(recursive: true);
        }
    }

    /// <summary>The files of the campaigns and the maps, in a fixed order.</summary>
    internal static IReadOnlyList<string> Stories(string root)
    {
        string? folder = Named(Directory.EnumerateDirectories(root), name: "Scenario");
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
