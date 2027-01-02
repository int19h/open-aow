using System.Security.Cryptography;
using Aow.Formats;
using Aow.Formats.Json;
using Aow.Formats.Original;
using Aow.Game.Net;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.Saves;

public sealed record ResumeSaveInfo(string Path, string LogicalPath, string RealFileName, string GameIdentity, int Day, bool IsCampaign, string? RealSaveHash)
{
    public override int GetHashCode() => throw new NotSupportedException("ResumeSaveInfo does not support identity hashing on the game thread (issue 417).");
}

public static class ResumeSave
{
    public const string FileName = "Most recent game state.oasg";

    public static string LogicalPathFor(GameEngine engine) => $"{engine.StartupDirectory}Save\\{FileName}";

    public static bool CanWrite(GameEngine engine, bool hasOpenDialog)
    {
        if (hasOpenDialog || engine.StrategicMapOrNull is not { } map || map.CombatMap is not null || map.SeatedPlayer is not { } seat
            || map.Players[seat] is not { PlayerType: PlayerType.Human, Status: PlayerStatus.Playing }
            || map.HasPendingEventLogs || map.AILockCount != 0
            || (engine.Status & (HexSpriteEngineStatuses.LoadingHsm | HexSpriteEngineStatuses.SavingHsm)) != HexSpriteEngineStatuses.None)
        {
            return false;
        }

        TokenExecutor executor = map.TokenManager.TokenExecutor;
        return PlayerIdExtensions.ToOriginal(seat) == executor.ActiveTokenControlIndex
            && !executor.Executing && executor.Events.Count == 0 && executor.SystemEvents.Count == 0
            && executor.TokenControls.All(static control => control.Events.Count == 0);
    }

    public static ResumeSaveInfo WriteSnapshot(GameEngine engine)
    {
        StrategicMap map = engine.StrategicMap;
        Campaign? campaign = engine.Campaign;
        string realFileName = campaign?.FileName ?? map.FileName;
        string gameIdentity = campaign is null ? ResumeGameState.IdentityOf(map) : ResumeGameState.IdentityOf(campaign);
        string logicalPath = LogicalPathFor(engine);
        string? realSaveHash = HashOf(realFileName);
        byte[]? previous = ReadBytes(logicalPath);
        if (campaign is not null)
        {
            engine.WriteCampaignPostmortem(logicalPath, resumeFileName: realFileName, resumeSaveHash: realSaveHash, shouldReplace: bytes => previous is null || !previous.AsSpan().SequenceEqual(bytes));
        }
        else
        {
            bool modified = map.Status.Contains(HexSpriteMapStatuses.Modified);
            try
            {
                engine.SaveHsm(logicalPath, progress: null, profile: GameProfile.WorldMap, resumeFileName: realFileName, resumeSaveHash: realSaveHash, shouldReplace: bytes => previous is null || !previous.AsSpan().SequenceEqual(bytes));
            }
            finally
            {
                map.RestoreModified(modified);
            }
        }

        return new ResumeSaveInfo(RtlHost.Files.HostPath(logicalPath), LogicalPath: logicalPath, RealFileName: realFileName, GameIdentity: gameIdentity, Day: map.Day, IsCampaign: campaign is not null, RealSaveHash: realSaveHash);
    }

    public static ResumeSaveInfo? Read(GameEngine engine)
    {
        ResumeSaveInfo? info = ReadNamed(engine, logicalPath: LogicalPathFor(engine));
        return info is null || info.GameIdentity.Length != 0 ? info : throw new InvalidDataException("The resume file has no game identity.");
    }

    public static ResumeSaveInfo? ReadNamed(GameEngine engine, string logicalPath)
    {
        if (!RtlHost.Files.FileExists(logicalPath))
        {
            return null;
        }

        using Stream stream = RtlHost.Files.Open(logicalPath, mode: FileOpenMode.Read | FileOpenMode.ShareDenyWrite);
        using MemoryStream memory = new();
        stream.CopyTo(memory);
        ReadResult read = GameFiles.Read(memory.ToArray(), fileName: logicalPath);
        (FileProfile profile, string _, JsonObject _, JsonValue _) = GameFiles.Envelope(read.Document, fileName: logicalPath);
        JsonObject? record = read.Document["$record"] as JsonObject;
        string identity = (record?["gameIdentity"] as JsonString)?.Value ?? "";
        string? recordedName = ((record?["resume"] as JsonObject)?["fileName"] as JsonString)?.Value;
        string realFileName = recordedName ?? ((read.Document["root"] as JsonObject)?["FileName"] is JsonString storedName && storedName.Value.Length != 0 ? storedName.Value : logicalPath);
        bool campaign = profile == GameProfile.Campaign.Profile;
        string? realSaveHash = ((record?["resume"] as JsonObject)?["realSaveHash"] as JsonString)?.Value;
        JsonObject? dayRoot = campaign && read.Document["root"] is JsonObject campaignRoot && campaignRoot["Map"] is JsonObject nested
            ? nested["root"] as JsonObject
            : read.Document["root"] as JsonObject;
        int day = dayRoot?["Day"] is JsonInteger value ? (int)value.Value : 0;
        return new ResumeSaveInfo(RtlHost.Files.HostPath(logicalPath), LogicalPath: logicalPath, RealFileName: realFileName, GameIdentity: identity, Day: day, IsCampaign: campaign, RealSaveHash: realSaveHash);
    }

    public static void Reconcile(GameEngine engine)
    {
        if (engine.StrategicMapOrNull is not { } map)
        {
            return;
        }

        ResumeSaveInfo? resume;
        try
        {
            resume = Read(engine);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ConversionException or InvalidDataException)
        {
            return;
        }
        if (resume is null)
        {
            return;
        }

        string identity = engine.Campaign is { } campaign ? ResumeGameState.IdentityOf(campaign) : ResumeGameState.IdentityOf(map);
        string realName = FileBoundary.ReadName(resume.RealFileName);
        bool realSaveChanged = RtlHost.Files.FileExists(realName) && resume.RealSaveHash != HashOf(resume.RealFileName);
        DateTime? realSaveTime = RtlHost.Files.LastWriteTime(realName);
        DateTime? resumeTime = RtlHost.Files.LastWriteTime(resume.LogicalPath);
        if (resume.GameIdentity != identity || realSaveChanged || (realSaveTime is not null && resumeTime is not null && realSaveTime.Value.ToUniversalTime() > resumeTime.Value.ToUniversalTime()))
        {
            _ = RtlHost.Files.DeleteFile(resume.LogicalPath);
        }
    }

    private static byte[]? ReadBytes(string fileName)
    {
        if (!RtlHost.Files.FileExists(fileName))
        {
            return null;
        }
        using Stream stream = RtlHost.Files.Open(fileName, mode: FileOpenMode.Read | FileOpenMode.ShareDenyWrite);
        using MemoryStream memory = new();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    private static string? HashOf(string fileName)
    {
        string readName = FileBoundary.ReadName(fileName);
        if (!RtlHost.Files.FileExists(readName))
        {
            return null;
        }
        using Stream stream = RtlHost.Files.Open(readName, mode: FileOpenMode.Read | FileOpenMode.ShareDenyWrite);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    public static void Invalidate(GameEngine engine)
    {
        string logicalPath = LogicalPathFor(engine);
        if (RtlHost.Files.FileExists(logicalPath))
        {
            _ = RtlHost.Files.DeleteFile(logicalPath);
        }
    }

    public static void InvalidateIfUnchanged(GameEngine engine, DateTime? expectedWriteTime)
    {
        string logicalPath = LogicalPathFor(engine);
        if (expectedWriteTime is { } expected && RtlHost.Files.LastWriteTime(logicalPath) is { } actual && actual.ToUniversalTime() == expected.ToUniversalTime())
        {
            _ = RtlHost.Files.DeleteFile(logicalPath);
        }
    }
}
