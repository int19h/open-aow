using Aow.Formats;
using Aow.Formats.Tree;
using Aow.Game.Saves;
using Aow.Game.World.Map;
using Aow.Rtl;
using Aow.Rtl.Host;
using static Aow.Rtl.DelphiPaths;

namespace Aow.Game;

// One checked tactical template for the city and production previews. Every opening builds a new
// map from that tree. A real battle does not read or write this entry.
public partial class GameEngine
{
    private CheckedTemplate? _checkedTemplate;

    /// <summary>Whether a preview still holds a checked template. A failed open clears it.</summary>
    internal bool HoldsCheckedTemplate => _checkedTemplate is not null;

    // The file the layers resolved, its length and write time, and the profile of the check.
    // A preview hits only when all of those still match. The bytes stay unread on a hit.
    internal (GameMap? Map, FileLogRecord? Record) LoadCheckedPreview(string fileName, GameProfile profile)
    {
        string fullName = ExpandFileName(fileName);
        List<DroppedObject> owned = [];
        if (CachedTree(fullName, profile) is { } cached)
        {
            GameReadFailures.BeginLoad();
            (GameMap? map, FileLogRecord? record) = InstallOpenedMap(fullName, profile, tree: cached, edit: false, progress: null, drops: owned, owned: owned);
            if (map is null)
            {
                _checkedTemplate = null;
            }

            return (map, record);
        }

        TemplateStamp? before = ReadStamp(fullName, profile);
        FileOutcome<GameFileTree> opened = FileBoundary.Open(fullName, profile: profile);
        if (opened is not FileOutcome<GameFileTree>.Worked { Value: var tree })
        {
            _checkedTemplate = null;
            return (Map: null, Record: opened.Refusal);
        }

        TemplateStamp? after = ReadStamp(fullName, profile);
        (GameMap? installed, FileLogRecord? failure) = InstallOpenedMap(fullName, profile, tree: tree, edit: false, progress: null, drops: owned, owned: owned);
        _checkedTemplate = installed is not null && before is { } start && after is { } end && start.Matches(end)
            ? new CheckedTemplate { Stamp = end, Tree = tree }
            : null;
        return (installed, failure);
    }

    private GameFileTree? CachedTree(string fullName, GameProfile profile)
        => _checkedTemplate is { } cached && ReadStamp(fullName, profile) is { } stamp && cached.Stamp.Matches(stamp)
            ? cached.Tree
            : null;

    // Length comes from a seek of the resolved file. The template bytes are not read here.
    private static TemplateStamp? ReadStamp(string fullName, GameProfile profile)
    {
        IFileSystem files = RtlHost.Files;
        try
        {
            if (!files.FileExists(fullName))
            {
                return null;
            }

            DateTime? written = files.LastWriteTime(fullName);
            if (written is not DateTime writeTime)
            {
                return null;
            }

            using Stream stream = files.Open(fullName, mode: FileOpenMode.Read);
            return stream.CanSeek
                ? new TemplateStamp
                {
                    HostPath = files.HostPath(fullName),
                    Layer = files.Layer(fullName),
                    Length = stream.Length,
                    WriteTime = writeTime,
                    Profile = profile.Name,
                }
                : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    private sealed class CheckedTemplate
    {
        public required TemplateStamp Stamp { get; init; }
        public required GameFileTree Tree { get; init; }
    }

    private readonly struct TemplateStamp
    {
        public required string HostPath { get; init; }
        public required string Layer { get; init; }
        public required long Length { get; init; }
        public required DateTime WriteTime { get; init; }
        public required string Profile { get; init; }

        public bool Matches(TemplateStamp other)
            => HostPath == other.HostPath
            && Layer == other.Layer
            && Length == other.Length
            && WriteTime == other.WriteTime
            && Profile == other.Profile;
    }
}
