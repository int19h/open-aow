using System.IO.Compression;
using Aow.Formats;
using Aow.Formats.Json;
using Aow.Game.Saves;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Headless;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 797. The saves of a phone are compressed and the saves of a desktop are open JSON. The JSON
/// inside is the same, each form loads to the same game, and no other document is compressed.
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class CompressedSaveTests
{
    public enum SavedGame
    {
        Save,
        CampaignSave,
        Autosave,
        CampaignAutosave,
    }

    private static byte[] Gzip(byte[] text)
    {
        using MemoryStream output = new();
        using (GZipStream packer = new(output, compressionLevel: CompressionLevel.Optimal, leaveOpen: true))
        {
            packer.Write(text);
        }

        return output.ToArray();
    }

    private static DialogReviewFold3Tests.RunningGame Open(bool campaign)
    {
        DialogReviewFold3Tests.RunningGame game = DialogReviewFold3Tests.RunningGame.Open();
        try
        {
            _ = game.InstallScenario("donor.oasg", day: 9);
            if (campaign)
            {
                game.EnsureCampaignClass();
                game.Engine.NewCampaign(WorldMapCampaign.ClassId);
                game.Engine.Campaign!.ScenarioStarted = true;
                typeof(StrategicMap).GetProperty(nameof(StrategicMap.GameType))!.SetValue(game.Engine.StrategicMap, value: GameType.Campaign);
            }

            return game;
        }
        catch
        {
            game.Dispose();
            throw;
        }
    }

    // The path of the file that the game wrote with the setting of the host.
    private static string Write(DialogReviewFold3Tests.RunningGame game, SavedGame kind, bool compresses)
    {
        using IDisposable setting = RtlHost.IsolateCompressesSaves(compresses);
        string name;
        switch (kind)
        {
            case SavedGame.Save:
                name = "game.oasg";
                game.Engine.SaveHsm(Path.Combine(game.SaveDirectory, name), progress: null, profile: GameProfile.WorldMap);
                break;
            case SavedGame.CampaignSave:
                name = "game.oacg";
                game.Engine.SaveCampaign(Path.Combine(game.SaveDirectory, name));
                break;
            case SavedGame.Autosave:
            case SavedGame.CampaignAutosave:
            default:
                name = kind == SavedGame.Autosave ? "autosave.oasg" : "autosave.oacg";
                new PlayerControl(null) { Holder = game.Engine }.AutoSave();
                break;
        }

        return Path.Combine(game.SaveDirectory, name);
    }

    [Theory]
    [InlineData(SavedGame.Save)]
    [InlineData(SavedGame.CampaignSave)]
    [InlineData(SavedGame.Autosave)]
    [InlineData(SavedGame.CampaignAutosave)]
    public void TheHostDecidesTheFormAndEachSaveReplacesTheOther(SavedGame kind)
    {
        bool campaign = kind is SavedGame.CampaignSave or SavedGame.CampaignAutosave;
        GameProfile profile = campaign ? GameProfile.Campaign : GameProfile.WorldMap;
        using DialogReviewFold3Tests.RunningGame game = Open(campaign);
        List<FileLogRecord> log = [];
        Action<FileLogRecord>? previousLog = FileBoundary.Log;
        FileBoundary.Log = log.Add;
        try
        {
            byte[] open = File.ReadAllBytes(Write(game, kind, compresses: false));
            string path = Write(game, kind, compresses: true);
            byte[] compressed = File.ReadAllBytes(path);
            FileOutcome<GameFileTree> opened = FileBoundary.Open(path, profile: profile);
            byte[] openAgain = File.ReadAllBytes(Write(game, kind, compresses: false));

            Assert.Equal(DocumentPacking.Open, PackedDocument.PackingOf(open));
            Assert.Equal(DocumentPacking.Zstandard, PackedDocument.PackingOf(compressed));
            Assert.Equal(open, PackedDocument.Unpack(compressed));
            Assert.Equal(open, openAgain);
            _ = Assert.IsType<FileOutcome<GameFileTree>.Worked>(opened);
            Assert.All(log, static record => Assert.True(record.Succeeded, userMessage: record.ToJson()));
            Assert.Equal(["write OwnJson", "write ZstandardOwnJson", "open ZstandardOwnJson", "write OwnJson"], log.Select(static record => $"{record.Report.Operation} {record.Report.Format}"));
        }
        finally
        {
            FileBoundary.Log = previousLog;
        }
    }

    [Theory]
    [InlineData(DocumentPacking.Open)]
    [InlineData(DocumentPacking.Gzip)]
    [InlineData(DocumentPacking.Zstandard)]
    public void EachFormOfACampaignSaveOpensFromTheLoadWindow(DocumentPacking packing)
    {
        using DialogReviewFold3Tests.RunningGame game = Open(campaign: true);
        game.Engine.Campaign!.CurrentScenarioId = 9;
        string path = Write(game, kind: SavedGame.CampaignSave, compresses: packing == DocumentPacking.Zstandard);
        if (packing == DocumentPacking.Gzip)
        {
            File.WriteAllBytes(path, bytes: Gzip(File.ReadAllBytes(path)));
        }

        Assert.Equal(packing, PackedDocument.PackingOf(File.ReadAllBytes(path)));
        game.Engine.CloseCampaign();
        StrategicMap live = game.Engine.StrategicMap!;
        game.AskByLoading("game.oacg");
        if (ReferenceEquals(live, game.Engine.StrategicMap))
        {
            game.OpenDeferredGame();
        }

        Assert.Equal(9, game.Engine.Campaign?.CurrentScenarioId);
        Assert.NotSame(live, game.Engine.StrategicMap);
        Assert.Equal(9, game.Engine.StrategicMap?.Day);
    }

    [Fact]
    public void AListStaysOpen()
    {
        using DialogReviewFold3Tests.RunningGame game = DialogReviewFold3Tests.RunningGame.Open();
        using IDisposable setting = RtlHost.IsolateCompressesSaves(compresses: true);
        string path = Path.Combine(game.SaveDirectory, "list.oahl");
        using HeroLibrary list = new(null) { Holder = game.Engine, LibraryName = "Mine" };
        FileBoundary.Save(path, profile: GameProfile.HeroList, root: list);
        Assert.Equal(DocumentPacking.Open, PackedDocument.PackingOf(File.ReadAllBytes(path)));
    }

    [Fact]
    public void OnlyTheSavedGamesAreCompressed()
    {
        Assert.True(GameProfile.WorldMap.WritesSave);
        Assert.True(GameProfile.Campaign.WritesSave);
        Assert.False(GameProfile.TacticalMap.WritesSave);
        Assert.False(GameProfile.ScenarioSet.WritesSave);
        Assert.False(GameProfile.HeroList.WritesSave);
        Assert.False(GameProfile.ItemList.WritesSave);
    }

    [Fact]
    public void TheInstalledHostSetsTheForm()
    {
        Assert.False(RtlHost.CompressesSaves);
        RtlHost.InstallHost(new PhoneHost(EngineFixture.Services));
        try
        {
            Assert.True(RtlHost.CompressesSaves);
        }
        finally
        {
            EngineFixture.InstallServices();
        }

        Assert.False(RtlHost.CompressesSaves);
    }

    private sealed class PhoneHost(IRtlHost inner) : IRtlHost
    {
        public IFileSystem Files => inner.Files;
        public IDialogService Dialogs => inner.Dialogs;
        public IClock Clock => inner.Clock;
        public ISettingsStore Settings => inner.Settings;
        public string ExecutableName => inner.ExecutableName;
        public string GameRoot => inner.GameRoot;
        public Microsoft.Extensions.Logging.ILoggerFactory LoggerFactory => inner.LoggerFactory;
        public bool CompressesSaves => true;
    }

    // A played game, not a map of one field: the document and the engine image are equal in every form.
    [Theory]
    [InlineData("After the Fall 2.asg")]
    [InlineData("autosave.asg")]
    public void APlayedSaveIsTheSameGameInEveryForm(string name)
    {
        byte[] text = GameFiles.Write(GameFiles.Import(File.ReadAllBytes(TestData.RequireSave(name)), GameProfile.WorldMap.Profile, kind: "save", fileName: name).Document);
        GameFileResult open = Load(text);
        foreach (byte[] bytes in (byte[][])[Gzip(text), PackedDocument.Pack(text)])
        {
            Assert.True(bytes.Length * 8 < text.Length, userMessage: $"{bytes.Length} of {text.Length} bytes");
            GameFileResult packed = Load(bytes);
            Assert.Equal(open.Bytes, packed.Bytes);
            Assert.Equal(text, GameFiles.Write(packed.Document!));
        }

        static GameFileResult Load(byte[] bytes)
        {
            GameFileResult result = GameBoundary.PrepareLoad(bytes, fileName: "game.oasg", use: GameProfile.WorldMap, FormatMapping.Validators);
            Assert.True(result.Succeeded, userMessage: result.Report.Error?.ToString());
            return result;
        }
    }

    [Fact]
    public void ACutOrDamagedSaveIsRefusedAndTheGameStays()
    {
        using DialogReviewFold3Tests.RunningGame game = Open(campaign: false);
        string path = Write(game, kind: SavedGame.Save, compresses: true);
        byte[] good = File.ReadAllBytes(path);
        byte[] damaged = [.. good];
        damaged[good.Length / 2] ^= 0xFF;
        StrategicMap live = game.Engine.StrategicMap!;
        foreach (byte[] bad in (byte[][])[damaged, good[..(good.Length / 2)], good[..^1], good[..4]])
        {
            File.WriteAllBytes(path, bytes: bad);
            foreach (string operation in (string[])["open", "preview"])
            {
                FileOutcome<GameFileTree> opened = FileBoundary.Open(path, profile: GameProfile.WorldMap, operation: operation);
                FormatDiagnostic error = opened.Refusal!.Report.Error!;
                Assert.Equal(Codes.Compression, error.Code);
                Assert.StartsWith("The Zstandard document is corrupt: ", error.Message);
            }

            _ = Assert.IsType<FileOutcome<byte[]>.Refused>(FileBoundary.ListingHeader(path, profile: GameProfile.WorldMap, count: 16));
            Assert.NotNull(game.Engine.LoadHsm(path, edit: false, progress: null, profile: GameProfile.WorldMap).Record);
            Assert.Same(live, game.Engine.StrategicMap);
        }

        // Damage in the mark hides the form, and the file is no original.
        damaged = [.. good];
        damaged[0] ^= 0xFF;
        File.WriteAllBytes(path, bytes: damaged);
        Assert.Equal(GameFiles.Damaged(path), FileBoundary.Open(path, profile: GameProfile.WorldMap, operation: "preview").Refusal!.Report.Error);
        _ = Assert.IsType<FileOutcome<byte[]>.Refused>(FileBoundary.ListingHeader(path, profile: GameProfile.WorldMap, count: 16));
        Assert.NotNull(game.Engine.LoadHsm(path, edit: false, progress: null, profile: GameProfile.WorldMap).Record);
        Assert.Same(live, game.Engine.StrategicMap);

        File.WriteAllBytes(path, bytes: good);
        Assert.Equal(16, Assert.IsType<FileOutcome<byte[]>.Worked>(FileBoundary.ListingHeader(path, profile: GameProfile.WorldMap, count: 16)).Value.Length);
    }

    [Fact]
    public void TheHeadlessHostKnowsACompressedCampaign()
    {
        byte[] campaign = PackedDocument.Pack(JsonWriter.ToUtf8(new JsonObject()
            .Add("$format", new JsonString(OwnFormat.FormatName))
            .Add("$version", new JsonInteger(OwnFormat.CurrentVersion))
            .Add("$kind", new JsonString("campaign-save"))
            .Add("$container", new JsonObject().Add("profile", new JsonString("campaign")))
            .Add("root", new JsonObject())));
        Assert.Equal(SaveKind.Campaign, SaveDocument.Kind(campaign));
    }
}
