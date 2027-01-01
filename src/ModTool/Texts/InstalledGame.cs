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
    public static LanguageFolder Export(string gameFolder, string tag)
    {
        string root = Path.GetFullPath(gameFolder);
        if (!Directory.Exists(root))
        {
            throw new ToolException($"The folder {root} does not exist.");
        }

        Dictionary<string, MldDictionary> dictionaries = Dictionaries(root);
        return dictionaries.Count == 0
            ? throw new ToolException($"The folder {root} has no dictionary of the original game in its folder Dict.")
            : LanguageExport.From(GameTexts.Collect(dictionaries, asked: AskedTexts(root)), tag: tag);
    }

    // The names of the files have other letter cases in some copies of the game.
    private static Dictionary<string, MldDictionary> Dictionaries(string root)
    {
        Dictionary<string, MldDictionary> dictionaries = [];
        string? folder = Directory.EnumerateDirectories(root).FirstOrDefault(path => Path.GetFileName(path).Equals("Dict", comparisonType: StringComparison.OrdinalIgnoreCase));
        foreach (string domain in folder is null ? [] : GameTexts.Domains)
        {
            if (Directory.EnumerateFiles(folder!).FirstOrDefault(path => Path.GetFileName(path).Equals($"{domain}.mld", comparisonType: StringComparison.OrdinalIgnoreCase)) is { } path)
            {
                using FileStream stream = File.OpenRead(path);
                MldDictionary dictionary = new();
                dictionary.Read(stream);
                dictionaries.Add(domain, value: dictionary);
            }
        }

        return dictionaries;
    }

    // The game runs in English with a user folder of its own, so a language folder of the player does not matter.
    private static List<(string Text, TextPlace Place)> AskedTexts(string root)
    {
        List<(string Text, TextPlace Place)> texts = [];
        HashSet<(string Text, TextPlace Place)> known = [];
        DirectoryInfo userFolder = Directory.CreateTempSubdirectory("openaow-aowmod-");
        try
        {
            RtlHost.InstallHost(new QuietHost(root, files: new LayeredFileSystem(root, userDirectory: userFolder.FullName)));
            LocalizationRuntime.Recorder = (text, place) =>
            {
                if (known.Add((text, place)))
                {
                    texts.Add((text, place));
                }
            };
            using MainForm form = MainForm.Create(new HeadlessDisplayHost(userFolder.FullName) { CaptureWhen = static () => false }, mute: true, audioOutput: false);
            ReadStories(form.UI.Engine, root);
            return texts;
        }
        finally
        {
            LocalizationRuntime.Recorder = null;
            userFolder.Delete(recursive: true);
        }
    }

    // A campaign and a map translate their texts when they are read. Many texts of the maps are in no dictionary.
    private static void ReadStories(GameEngine engine, string root)
    {
        string? folder = Directory.EnumerateDirectories(root).FirstOrDefault(path => Path.GetFileName(path).Equals("Scenario", comparisonType: StringComparison.OrdinalIgnoreCase));
        if (folder is null)
        {
            return;
        }

        foreach (string path in Directory.EnumerateFiles(folder, searchPattern: "*", searchOption: SearchOption.AllDirectories).Order(StringComparer.OrdinalIgnoreCase).ThenBy(path => path, comparer: StringComparer.Ordinal))
        {
            switch (Path.GetExtension(path).ToLowerInvariant())
            {
                case ".cam":
                    (WorldMapCampaign? campaign, FileLogRecord? record) = engine.TryReadCampaign(path, tree: FileBoundary.OpenOrRaise(path, profile: GameProfile.Campaign), dropped: []);
                    using (campaign ?? throw Unread(path, record))
                    {
                    }

                    break;
                case ".hsm" or ".csm":
                    // A map that is read is closed only as the map of the game. The next one does that.
                    (GameMap? map, FileLogRecord? mapRecord) = engine.LoadHsm(path, edit: false, progress: null, profile: GameProfile.WorldMap, dropped: []);
                    if (map is null)
                    {
                        throw Unread(path, record: mapRecord);
                    }

                    break;
                default:
                    break;
            }
        }
    }

    // A file left out would lose its translations in the next merge, so the tool stops.
    private static ToolException Unread(string path, FileLogRecord? record) => new($"The file {path} was not read. {record}");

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
