// Translated from AoWE.pas.
using System.Globalization;
using Aow.Engine.Nodes;
using Aow.Formats;
using Aow.Game.Draw;
using Aow.Game.Saves;
using Aow.Game.Session;
using Aow.Game.Text;
using Aow.Game.World.Map;
using Aow.Rtl;
using Aow.Rtl.Host;
using Aow.Rtl.Localize;
using static Aow.Rtl.DelphiStreams;
using static Aow.Rtl.DelphiStrings;
using static Aow.Rtl.DelphiTextCompare;

namespace Aow.Game.Net;

// Why an attachment is not taken this poll. None means the destination is set. File means the
// bytes were read completely and are not a turn this game takes for a reason in the file. Game
// means the same bytes pass when the local address or the stored games change. Unstable means
// the read did not finish, and the next poll tries again.
internal enum IncomingRejection
{
    None,
    File,
    Game,
    Unstable,
}

// The destination ValidateIncomingGame already returned, with the reason it is empty.
internal readonly record struct IncomingMail(string Destination, IncomingRejection Rejection);

// What the stored index of the e-mail games has to say about a write over it.
internal enum EmailIndexState
{
    // The list has every game of the index, or there is no index.
    Loaded,

    // The index is there and was not read. Save never writes over it.
    Unread,

    // The index was read and refused, and it is still in its place. It moves aside before the first write.
    Rejected,
}

// games
public sealed class EmailGameControl : EngineObject
{
    // Diplomacy.pas:2489
    public EmailGameControl(CustomNode? owner) : base(owner) => _games = new EmailGameList(null) { Holder = CreationHolder() };

    private readonly EmailGameList _games;

    // deviations.md section 370
    private EmailIndexState _indexState;

    // The message about the refused index, for the time when it moved aside.
    private string _refusalText = "";

    // Whether the last write failed. The player heard of it then.
    private bool _isUnsaved;

    private string IndexFileName => $"{Engine.StartupDirectory}EmailIn\\egames.pfs";

    // Diplomacy.pas:2498
    public int CreateUniqueLocalId()
    {
        int result = 1;
        while (_games.IndexOfUniqueLocalId(result) != -1)
        {
            result += 1;
        }

        return result;
    }

    // Diplomacy.pas:2504
    public void Load()
    {
        _games.Clear();
        _indexState = EmailIndexState.Loaded;
        string fileName = IndexFileName;
        NamePresence presence = RtlHost.Files.PresenceOf(fileName);
        if (presence == NamePresence.Unreadable)
        {
            ReportUnreadIndex(fileName, reason: "The system refuses to show it.", message: PortText.EmailIndexUnread);
        }

        if (presence != NamePresence.Taken)
        {
            return;
        }

        int checksum;
        try
        {
            checksum = GetFileCrc32(fileName);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            ReportUnreadIndex(fileName, reason: error.Message, message: PortText.EmailIndexUnread);
            return;
        }

        int savedChecksum = Engine.Registry.ReadEmailGamesCrc();
        if (checksum != savedChecksum)
        {
            const string reason = "The checksum does not match.";
            if (RtlHost.Settings is { IsFileUnread: true })
            {
                // The checksum is in the settings file, and the next start can have it again.
                ReportUnreadIndex(fileName, reason: reason, message: PortText.EmailIndexWithoutSettings);
            }
            else
            {
                RefuseIndex(fileName, reason: reason, message: savedChecksum == 0 ? PortText.EmailIndexForeign : PortText.EmailIndexDamaged);
            }

            return;
        }

        try
        {
            Engine.ReadFromFile(fileName, engineObject: _games, progress: null);
        }
        catch (Exception error) when (error is ConversionException or EndOfStreamException)
        {
            _games.Clear();
            RefuseIndex(fileName, reason: error.Message, message: PortText.EmailIndexDamaged);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            _games.Clear();
            ReportUnreadIndex(fileName, reason: error.Message, message: PortText.EmailIndexUnread);
        }
    }

    private void ReportUnreadIndex(string fileName, string reason, string message)
    {
        _indexState = EmailIndexState.Unread;
        HostLog.Warning(RtlHost.Logger, text: $"The e-mail game index was not loaded: {fileName}. {reason}");
        Engine.DeferUserMessage(IndexMessage(message, path: RtlHost.Files.HostPath(fileName)));
    }

    internal static string IndexMessage(string text, string path)
    {
        // The path is the list. The clause is about the settings file, so a phone does not put the list there.
        if (text == PortText.EmailIndexWithoutSettings && !RtlHost.PlayerSeesFiles)
        {
            PlayerFiles.NoteLeftOut(PortMessage.FormatEnglish(text, arguments: [(FormatArg)path]));
            return PortMessage.Translate(IndexClosed(text));
        }

        return PlayerFiles.Sentence(text, closed: IndexClosed(text), paths: [path]);
    }

    private static string IndexClosed(string text) => text switch
    {
        PortText.EmailIndexUnread => PortText.EmailIndexUnreadClosed,
        PortText.EmailIndexWithoutSettings => PortText.EmailIndexWithoutSettingsClosed,
        PortText.EmailIndexForeign => PortText.EmailIndexForeignClosed,
        PortText.EmailIndexDamaged => PortText.EmailIndexDamagedClosed,
        PortText.EmailIndexNotWritten => PortText.EmailIndexNotWrittenClosed,
        _ => throw new InvalidOperationException("An e-mail index message has no phone sentence."),
    };

    private void RefuseIndex(string fileName, string reason, string message)
    {
        HostLog.Warning(RtlHost.Logger, text: $"The e-mail game index was not loaded: {fileName}. {reason}");
        // A write lands in the folder of the player and leaves a file of the installation as it is.
        if (RtlHost.Files.Layer(fileName) == "root")
        {
            return;
        }

        _indexState = EmailIndexState.Rejected;
        _refusalText = message;
        _ = MoveRefusedIndex(fileName);
    }

    // The next start finds no index then, so the player hears of this one once.
    private bool MoveRefusedIndex(string fileName)
    {
        IFileSystem files = RtlHost.Files;
        string copy;
        try
        {
            (copy, _) = RefusedFile.CopyName(fileName, bytes: ReadAll(fileName), presenceOf: files.PresenceOf, readAll: ReadAll);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
            return false;
        }

        // A copy that is there already has the same bytes.
        if (!files.ReplaceFile(fileName, target: copy))
        {
            return false;
        }

        _indexState = EmailIndexState.Loaded;
        Engine.DeferUserMessage(IndexMessage(_refusalText, path: files.HostPath(copy)));
        return true;
    }

    private static byte[] ReadAll(string fileName)
    {
        using Stream stream = RtlHost.Files.Open(fileName, mode: FileOpenMode.Read | FileOpenMode.ShareDenyWrite);
        using MemoryStream memory = new();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    // Whether a write loses no index that this list does not have. An index that the player took away is no longer in the way.
    private bool CanReplaceIndex(string fileName)
    {
        if (_indexState == EmailIndexState.Unread && RtlHost.Files.PresenceOf(fileName) != NamePresence.Free)
        {
            HostLog.Warning(RtlHost.Logger, text: $"The e-mail game index was not written: {fileName}. The file there was not read.");
            return false;
        }

        if (_indexState == EmailIndexState.Rejected && RtlHost.Files.PresenceOf(fileName) != NamePresence.Free && !MoveRefusedIndex(fileName))
        {
            ReportUnsaved(fileName, reason: "The refused file there cannot be moved.");
            return false;
        }

        _indexState = EmailIndexState.Loaded;
        return true;
    }

    // Diplomacy.pas:2514
    public void Save()
    {
        try
        {
            string fileName = IndexFileName;
            if (!CanReplaceIndex(fileName))
            {
                return;
            }

            // A write that fails in the middle leaves the old index.
            FileBoundary.Replace(RtlHost.Files, fileName: fileName, bytes: Engine.WriteObjectImage(_games, progress: null, classTable: "game"));
            _isUnsaved = false;
            int fileCrc = GetFileCrc32(fileName);
            Engine.Registry.WriteEmailGamesCrc(fileCrc);
        }
        catch (Exception error)
        {
            HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
            ReportUnsaved(IndexFileName, reason: error.Message);
        }
    }

    /// <summary>Writes the index again when its last write failed. The exit and the way to the background call it.</summary>
    public void SaveAgain()
    {
        if (_isUnsaved)
        {
            Save();
        }
    }

    // Once for a row of failed writes, so the last failed write of a run is never silent.
    private void ReportUnsaved(string fileName, string reason)
    {
        HostLog.Warning(RtlHost.Logger, text: $"The e-mail game index was not written: {fileName}. {reason}");
        if (!_isUnsaved)
        {
            _isUnsaved = true;
            Engine.DeferUserMessage(IndexMessage(PortText.EmailIndexNotWritten, path: RtlHost.Files.HostPath(fileName)));
        }
    }

    // Diplomacy.pas:2525
    public EmailGame? FindEmailGame(EmailGame game)
    {
        int index = _games.IndexOfUniqueLocalId(game.UniqueLocalId);
        return index != -1 && game.UniqueId != 0 && _games[index].UniqueId == game.UniqueId
            ? _games[index]
            : null;
    }

    // Diplomacy.pas:2535
    public bool EmailGameRestarted(EmailGame game)
    {
        if (game.SecurityId != 0)
        {
            EmailGame? localGame = FindEmailGame(game);
            return localGame is null || game.SecurityId != localGame.SecurityId;
        }
        else
        {
            return false;
        }
    }

    // Diplomacy.pas:2546
    public int GenerateSecurityId() => Engine.Random.Next(PixelFormats.ElapsedMilliseconds & 0xFF_FF_FF) + 1;

    // Diplomacy.pas:2549
    public bool UpdateGame(EmailGame game)
    {
        EmailGame? localGame = FindEmailGame(game);
        if (localGame is not null)
        {
            localGame.LastDay = game.LastDay;
            localGame.SecurityId = GenerateSecurityId();
            game.SecurityId = localGame.SecurityId;
            Save();
            return true;
        }
        else
        {
            return false;
        }
    }

    // Diplomacy.pas:2564
    public EmailGame CreateEmailGame(string name, string emailAddress)
    {
        EmailGame result = new(null)
        {
            Holder = CreationHolder(),
            EmailAddress = emailAddress,
            UniqueLocalId = CreateUniqueLocalId(),
            UniqueId = Engine.Random.Next(PixelFormats.ElapsedMilliseconds & 0xFF_FF_FF) + 1,
            SecurityId = GenerateSecurityId(),
            Name = name
        };
        result.SetOwner(_games);
        Save();
        return result;
    }

    // Diplomacy.pas:2576
    public string ValidateIncomingGame(string fileName, string destination)
        => ValidateIncomingGame(fileName, destination: destination, onFailure: null).Destination;

    internal IncomingMail ValidateIncomingGame(string fileName, string destination, Action<Exception>? onFailure)
        => ValidateIncoming(destination, onFailure: onFailure, loadIncoming: () => Engine.CreatePreviewHsm<StrategicMap>(fileName, profile: GameProfile.WorldMap).Value);

    // The bytes were already read. The preview does not open fileName.
    internal IncomingMail ValidateIncomingGame(byte[] bytes, string fileName, string destination, Action<Exception>? onFailure)
        => ValidateIncoming(destination, onFailure: onFailure, loadIncoming: () => Engine.CreatePreviewHsm<StrategicMap>(bytes, fileName: fileName, profile: GameProfile.WorldMap).Value);

    private IncomingMail ValidateIncoming(string destination, Action<Exception>? onFailure, Func<StrategicMap?> loadIncoming)
    {
        StrategicMap? incomingMap = null;
        StrategicMap? previousMap = null;
        IncomingRejection rejection = IncomingRejection.File;
        // { Addressability survives elimination of this assignment. }
        try
        {
            destination = "";
            incomingMap = loadIncoming();
            bool isCurrentPlayerValid = incomingMap is not null && incomingMap.ConnectionType == PlayerConnectionType.Email && PlayerIdExtensions.ToOriginal(incomingMap.CurrentPlayer) > 0;
            if (isCurrentPlayerValid)
            {
                // The test above found the map.
                int count = incomingMap!.Players.Count;
                isCurrentPlayerValid = PlayerIdExtensions.ToOriginal(incomingMap.CurrentPlayer) < count;
            }

            // A valid current player comes from a map that was read.
            if (isCurrentPlayerValid && incomingMap!.Players[incomingMap.CurrentPlayer].PbemSettings.Status.Contains(PbemPlayerStatuses.NewTurn))
            {
                if (CompareText(b: Engine.Registry.ReadLocalEmailAddress(), a: incomingMap.Players[incomingMap.CurrentPlayer].PbemSettings.EmailGame.EmailAddress) == 0)
                {
                    EmailGame? localGame = FindEmailGame(incomingMap.Players[incomingMap.CurrentPlayer].PbemSettings.EmailGame);
                    string name = "";
                    bool canOverwrite = false;
                    if (localGame is not null)
                    {
                        if (incomingMap.Day > localGame.LastDay)
                        {
                            name = incomingMap.Players[incomingMap.CurrentPlayer].PbemSettings.EmailGame.Name;
                            if (RtlHost.Files.FileExists($"{Engine.StartupDirectory}EmailIn\\{name}.asg"))
                            {
                                previousMap = Engine.CreatePreviewHsm<StrategicMap>($"{Engine.StartupDirectory}EmailIn\\{name}.asg", profile: GameProfile.WorldMap).Value;
                                if (previousMap is not null)
                                {
                                    // The previous map has its own player count (deviations.md section 100).
                                    bool isPreviousPlayerValid = PlayerIdExtensions.ToOriginal(previousMap.CurrentPlayer) > 0;
                                    if (isPreviousPlayerValid)
                                    {
                                        int count = previousMap.Players.Count;
                                        isPreviousPlayerValid = PlayerIdExtensions.ToOriginal(previousMap.CurrentPlayer) < count;
                                    }

                                    if (isPreviousPlayerValid)
                                    {
                                        Player? previousPlayer = previousMap.Players[previousMap.CurrentPlayer];
                                        Player? incomingPlayer = incomingMap.Players[incomingMap.CurrentPlayer];
                                        bool isSameGame = previousPlayer.PbemSettings.EmailGame.UniqueLocalId == incomingPlayer.PbemSettings.EmailGame.UniqueLocalId;
                                        if (isSameGame)
                                        {
                                            Player? previousPlayerForId = previousMap.Players[previousMap.CurrentPlayer];
                                            Player? incomingPlayerForId = incomingMap.Players[incomingMap.CurrentPlayer];
                                            isSameGame = previousPlayerForId.PbemSettings.EmailGame.UniqueId == incomingPlayerForId.PbemSettings.EmailGame.UniqueId;
                                        }

                                        if (isSameGame)
                                        {
                                            canOverwrite = true;
                                        }
                                    }
                                }
                            }
                        }
                        else
                        {
                            // The day is not past the day already stored for this game.
                            rejection = IncomingRejection.Game;
                        }
                    }
                    else
                    {
                        name = incomingMap.Players[incomingMap.CurrentPlayer].PbemSettings.EmailGame.Name;
                    }

                    if (!IsEmpty(name) && RtlHost.Files.PresenceOf($"{Engine.StartupDirectory}EmailIn") == NamePresence.Unreadable)
                    {
                        // No name in EmailIn is known to be free, so the turn stays where it is until the folder can be read.
                        rejection = IncomingRejection.Unstable;
                    }
                    else if (!IsEmpty(name))
                    {
                        int fileNumber = 0;
                        destination = $"{Engine.StartupDirectory}EmailIn\\{name}.asg";
                        while (!canOverwrite && RtlHost.Files.PresenceOf(destination) != NamePresence.Free)
                        {
                            fileNumber += 1;
                            destination = $"{Engine.StartupDirectory}EmailIn\\{name}{fileNumber.ToString(CultureInfo.InvariantCulture)}.asg";
                        }

                        rejection = IncomingRejection.None;
                    }
                }
                else
                {
                    // The turn is addressed to someone else.
                    rejection = IncomingRejection.Game;
                }
            }
        }
        catch (Exception error)
        {
            rejection = IncomingRejection.Unstable;
            if (onFailure is not null)
            {
                onFailure(error);
            }
            else
            {
                HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
            }
        }
        finally
        {
            try
            {
                previousMap?.Dispose();
            }
            finally
            {
                // A previous-map teardown failure still releases the incoming map (deviations.md section 112).
                incomingMap?.Dispose();
            }
        }
        return new IncomingMail(Destination: destination, Rejection: rejection);
    }

    // The local address and every stored e-mail game. Check E-mail reads a rejected turn of
    // another game, or a turn that is not due yet, again when this text changes.
    internal string IncomingDecisionKey()
    {
        string address = Engine.Registry.ReadLocalEmailAddress();
        List<string> parts =
        [
            Field(address),
            .. _games.Select(static game => string.Join(
                separator: "|",
                values:
                [
                    game.UniqueLocalId.ToString(CultureInfo.InvariantCulture),
                    game.UniqueId.ToString(CultureInfo.InvariantCulture),
                    game.LastDay.ToString(CultureInfo.InvariantCulture),
                    game.SecurityId.ToString(CultureInfo.InvariantCulture),
                    Field(game.Name),
                    Field(game.EmailAddress),
                ])),
        ];
        return string.Join(separator: "\n", values: parts);

        static string Field(string text) => text.Length.ToString(CultureInfo.InvariantCulture) + ":" + text;
    }

    private static int GetFileCrc32(string fileName)
    {
        MemoryStream contents = new();
        try
        {
            Stream fileStream = OpenFile(fileName, mode: FileOpenMode.Read);
            try
            {
                StreamExtensions.LoadFromStream(contents, source: fileStream);
                return EngineServices.GetCrc32(size: (int)contents.Length, buffer: (ReadOnlySpan<byte>)contents.GetBuffer());
            }
            finally
            {
                fileStream.Dispose();
            }
        }
        finally
        {
            contents.Dispose();
        }
    }
}
