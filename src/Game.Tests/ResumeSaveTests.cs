using Aow.Formats;
using Aow.Formats.Json;
using Aow.Game.Saves;
using Aow.Game.Session;
using Aow.Game.UI.Dialogs;
using Aow.Game.World.Map;

namespace Aow.Game.Tests;

[Collection("Engine")]
[EngineState]
public sealed class ResumeSaveTests
{
    [Fact]
    public void ASnapshotKeepsTheLiveGameAndRestoresItsRealName()
    {
        using DialogReviewFold3Tests.RunningGame game = DialogReviewFold3Tests.RunningGame.Open();
        _ = game.InstallScenario("real.oasg", day: 7);
        StrategicMap running = game.Engine.StrategicMap;
        string realName = running.FileName;
        running.SetModified();
        int random = game.Engine.Random.Seed;
        int defenders = running.DefendersSeed;

        ResumeSaveInfo written = ResumeSave.WriteSnapshot(game.Engine);

        Assert.Equal(realName, written.RealFileName);
        Assert.Equal(realName, running.FileName);
        Assert.True(running.Status.Contains(HexSpriteMapStatuses.Modified));
        Assert.Equal(random, game.Engine.Random.Seed);
        Assert.Equal(defenders, running.DefendersSeed);
        Assert.Equal(DocumentPacking.Open, PackedDocument.PackingOf(File.ReadAllBytes(written.Path)));
        FileOutcome<GameFileTree> opened = FileBoundary.Open(written.Path, profile: GameProfile.WorldMap);
        GameFileTree tree = Assert.IsType<FileOutcome<GameFileTree>.Worked>(opened).Value;
        Assert.Equal(realName, tree.ResumeFileName);
        Assert.Equal(written.GameIdentity, tree.GameIdentity);

        (bool Loaded, FileLogRecord? Record) loaded = General.LoadGame(game.General, name: written.Path);
        Assert.True(loaded.Loaded, userMessage: loaded.Record?.ToString());
        Assert.Equal(realName, game.Engine.StrategicMap.FileName);
        Assert.Equal(7, game.Engine.StrategicMap.Day);
    }

    [Fact]
    public void ARealSaveMakesAnOlderSnapshotStopCounting()
    {
        using DialogReviewFold3Tests.RunningGame game = DialogReviewFold3Tests.RunningGame.Open();
        _ = game.InstallScenario("manual.oasg", day: 3);
        string realName = game.Engine.StrategicMap.FileName;
        ResumeSaveInfo written = ResumeSave.WriteSnapshot(game.Engine);
        Assert.True(File.Exists(written.Path));

        game.Engine.SaveHsm(realName, progress: null, profile: GameProfile.WorldMap);
        ResumeSave.Reconcile(game.Engine);

        Assert.False(File.Exists(written.Path));
    }

    [Fact]
    public void ADifferentGameMakesTheOldSnapshotStopCounting()
    {
        using DialogReviewFold3Tests.RunningGame game = DialogReviewFold3Tests.RunningGame.Open();
        _ = game.InstallScenario("first.oasg", day: 2);
        ResumeSaveInfo written = ResumeSave.WriteSnapshot(game.Engine);

        _ = game.InstallScenario("second.oasg", day: 8);
        ResumeSave.Reconcile(game.Engine);

        Assert.False(File.Exists(written.Path));
    }

    [Fact]
    public void ACampaignSnapshotRestoresTheCampaignName()
    {
        using DialogReviewFold3Tests.RunningGame game = DialogReviewFold3Tests.RunningGame.Open();
        string mapName = game.InstallScenario("chapter.oasg", day: 5);
        game.EnsureCampaignClass();
        game.Engine.NewCampaign(WorldMapCampaign.ClassId);
        WorldMapCampaign campaign = game.Engine.Campaign!;
        campaign.ScenarioStarted = true;
        campaign.FileName = Path.Combine(game.SaveDirectory, "story.oacg");
        game.Engine.StrategicMap.FileName = mapName;
        game.Engine.StrategicMap.SetModified();

        ResumeSaveInfo written = ResumeSave.WriteSnapshot(game.Engine);

        Assert.Equal(campaign.FileName, written.RealFileName);
        Assert.Equal(5, ResumeSave.Read(game.Engine)!.Day);
        Assert.Equal(campaign.FileName, game.Engine.Campaign!.FileName);
        Assert.True(game.Engine.StrategicMap.Status.Contains(HexSpriteMapStatuses.Modified));
        game.Engine.StrategicMap.ResetModified();
        game.ArmDialogs();
        game.FileDialog.Mode = FileDialogMode.Load;
        game.FileDialog.SaveFileNameEdit.Text = written.Path;
        game.FileDialog.OpenbutClick();
        Assert.Equal(campaign.FileName, game.Engine.Campaign!.FileName);
        Assert.Equal(5, game.Engine.StrategicMap.Day);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void AFailedSnapshotKeepsTheOldFileWhole(int failure)
    {
        using DialogReviewFold3Tests.RunningGame game = DialogReviewFold3Tests.RunningGame.Open();
        _ = game.InstallScenario("atomic.oasg", day: 4);
        ResumeSaveInfo written = ResumeSave.WriteSnapshot(game.Engine);
        byte[] old = File.ReadAllBytes(written.Path);
        game.Engine.StrategicMap.Day += 1;
        IFileSystem previous = RtlHost.Files;
        RtlHost.Files = new FailingFiles(previous, failure);
        try
        {
            _ = Assert.Throws<GameFileErrorException>(() => ResumeSave.WriteSnapshot(game.Engine));
            Assert.Equal(old, File.ReadAllBytes(written.Path));
            Assert.False(File.Exists(FileBoundary.TemporaryFor(written.Path)));
        }
        finally
        {
            RtlHost.Files = previous;
        }
    }

    [Fact]
    public void ANormalExitDoesNotDeleteANewerSnapshotOfAnotherProcess()
    {
        using DialogReviewFold3Tests.RunningGame game = DialogReviewFold3Tests.RunningGame.Open();
        _ = game.InstallScenario("shared.oasg", day: 4);
        ResumeSaveInfo first = ResumeSave.WriteSnapshot(game.Engine);
        DateTime firstStamp = File.GetLastWriteTimeUtc(first.Path);
        ResumeSaveInfo second = ResumeSave.WriteSnapshot(game.Engine);
        DateTime secondStamp = File.GetLastWriteTimeUtc(second.Path);
        if (firstStamp == secondStamp)
        {
            File.SetLastWriteTimeUtc(second.Path, lastWriteTimeUtc: firstStamp.AddSeconds(1));
            secondStamp = RtlHost.Files.LastWriteTime(second.LogicalPath)!.Value;
        }

        ResumeSave.InvalidateIfUnchanged(game.Engine, expectedWriteTime: firstStamp);
        Assert.True(File.Exists(second.Path));
        Assert.Equal(secondStamp.ToUniversalTime(), RtlHost.Files.LastWriteTime(second.LogicalPath)!.Value.ToUniversalTime());
        ResumeSave.InvalidateIfUnchanged(game.Engine, expectedWriteTime: secondStamp);
        Assert.False(File.Exists(second.Path));
    }

    [Fact]
    public void TheRecordNeedsNoVersionChangeAndSurvivesTheOldEnvelopePath()
    {
        using DialogReviewFold3Tests.RunningGame game = DialogReviewFold3Tests.RunningGame.Open();
        _ = game.InstallScenario("record.oasg", day: 4);
        ResumeSaveInfo written = ResumeSave.WriteSnapshot(game.Engine);
        byte[] bytes = File.ReadAllBytes(written.Path);

        ReadResult read = GameFiles.Read(bytes, fileName: written.Path);
        _ = GameFiles.Envelope(read.Document, fileName: written.Path);
        byte[] normalized = GameFiles.Write(read.Document);
        JsonObject document = (JsonObject)JsonReader.Parse(normalized);
        JsonObject record = Assert.IsType<JsonObject>(document["$record"]);
        JsonObject resume = Assert.IsType<JsonObject>(record["resume"]);

        Assert.Equal(OwnFormat.CurrentVersion, ((JsonInteger)document["$version"]!).Value);
        Assert.Equal(written.RealFileName, ((JsonString)resume["fileName"]!).Value);
    }

    private sealed class FailingFiles(IFileSystem inner, int failure) : DelegatingFileSystem(inner)
    {
        public override Stream Open(string path, FileOpenMode mode)
        {
            if (mode == FileOpenMode.Create && failure == 1)
            {
                throw new UnauthorizedAccessException("The folder is read-only.");
            }
            Stream stream = Inner.Open(path, mode: mode);
            return mode == FileOpenMode.Create && failure == 0 ? new FullStream(stream) : stream;
        }

        public override bool ReplaceFile(string source, string target) => failure != 2 && Inner.ReplaceFile(source, target: target);
    }

    private sealed class FullStream(Stream inner) : Stream
    {
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => inner.Length;
        public override long Position { get => inner.Position; set => inner.Position = value; }

        public override void Flush() => inner.Flush();
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => inner.SetLength(value);

        public override void Write(byte[] buffer, int offset, int count)
        {
            inner.Write(buffer, offset, count: Math.Min(count, 1));
            throw new IOException("There is not enough space on the disk.");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                inner.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
