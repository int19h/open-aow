// Translated from HSEngine.pas.
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using Aow.Engine;

using Aow.Engine.Nodes;
using Aow.Engine.Storage;
using Aow.Formats;
using Aow.Formats.Tree;

using Aow.Game.Draw;
using Aow.Game.Saves;

using Aow.Game.Text;
using Aow.Game.World.Map;

using Aow.Rtl;
using Aow.Rtl.Host;
using Aow.Rtl.Localize;
using static Aow.Rtl.DelphiPaths;
using static Aow.Rtl.DelphiTextCompare;
using static Aow.Rtl.RtlHost;

namespace Aow.Game;

// _status, _hexSpriteSet, _hexSpriteMap, _hexSpriteSetSearchPath, _hssFileName, HexSpriteMapLoaded, HexSpriteMapClosing,
// FOnHSSLoaded, FOnHSSClose. The engine of the hex map: it owns the set (.hss: a 52-byte
// header, the stored set and a CRC32) and the map (.hsm: a 16-byte header and the stored map,
// compressed). the event lists are told when a map or a set is loaded or closed
public partial class GameEngine : OwningNode
{
    private GameMap? _hexSpriteMap;

    internal event EventHandler<GameMapEventArgs>? HexSpriteMapLoaded;

    internal event EventHandler<GameMapEventArgs>? HexSpriteMapClosing;

    /// <summary>
    /// The installed map is gone and the engine has none. A battle that was running has ended by then, so whoever kept
    /// an object of the map lets go of it here for good.
    /// </summary>
    internal event EventHandler? HexSpriteMapClosed;

    internal event EventHandler? HexSpriteSetLoaded;

    internal event EventHandler? HexSpriteSetClosing;

    private readonly Queue<string> _deferredUserMessages = [];
    private int _userMessageHoldCount;

    public void DeferUserMessage(string message)
    {
        if (_userMessageHoldCount == 0)
        {
            LegacyApplication.ShowMessage(message);
        }
        else
        {
            _deferredUserMessages.Enqueue(message);
        }
    }

    public void HoldUserMessages() => _userMessageHoldCount++;

    public void ReleaseUserMessages() => _userMessageHoldCount--;

    public IEnumerable<string> TakeDeferredUserMessages()
    {
        while (_deferredUserMessages.Count != 0)
        {
            yield return _deferredUserMessages.Dequeue();
        }
    }

    // HSEngine.pas:5210
    // The preflight of the file boundary finishes before the current map is closed. A refused
    // file leaves the current game and the file as they were (own-formats.md 2.7 and 4.1). The
    // read is the player's read. InstallReadMap closes the installed map and raises the loaded
    // event. A player-facing load passes a list for the objects the load goes on without
    // (issue 384). A caller that passes no list still records the first dropped object. The
    // preview uses that same policy, so a file the load accepts is not refused by the preview.
    public virtual (GameMap? Map, FileLogRecord? Record) LoadHsm(string fileName, bool edit, ProgressEvent? progress, GameProfile profile, ICollection<DroppedObject>? dropped = null)
    {
        (GameMap? Map, FileLogRecord? Record) opened = ReadGameBeside(fileName, progress: progress, profile: profile, dropped: dropped, edit: edit);
        if (opened.Map is null)
        {
            return opened;
        }

        InstallReadMap(opened.Map);
        return opened;
    }

    // Every load of a map file or of a stored map ends here. A map without a closed edge still plays, and the log says so, because a path
    // search beside that edge fails (deviations.md section 148).
    private void RaiseMapLoaded(GameMap map)
    {
        MapValidationReport report = new(new DelphiStringList());
        if (map.MapContainer is { } container)
        {
            for (int i = 0; i < container.LevelCount; i++)
            {
                _ = container[i].ValidateMapBeforeChildren(report);
            }
        }

        if (report.HasFailed)
        {
            HostLog.Warning(Logger, text: $"{map.FileName}: {report.Messages.Text}");
        }

        HexSpriteMapLoaded?.Invoke(this, e: new GameMapEventArgs(map));
    }

    // A tree load that returns nothing still leaves a located failure for the dialog
    // (own-formats.md 2.8).
    private FileLogRecord NoteTreeFailure(string fileName, GameProfile profile, string operation, Exception error)
        => FileBoundary.RecordLoadFailure(fileName, profile: profile, operation: operation, error: error);

    // A failed load disposes the partial map after the load error is recorded. A throw from that
    // disposal is a second failure. It is logged here and does not replace the load record. The
    // loading flag is cleared either way. When the partial map is the installed map, the slot is
    // cleared too.
    private void DiscardFailedMap(GameMap? map, bool installed)
    {
        try
        {
            map?.Dispose();
        }
        catch (Exception error)
        {
            HostLog.FallbackAtCallSite(Logger, error: error);
        }
        finally
        {
            if (installed)
            {
                SetHexSpriteMap(null);
            }

            Status &= ~HexSpriteEngineStatuses.LoadingHsm;
        }
    }

    // Releases the installed map. Every step runs, and the first exception reaches the caller.
    // The slot is cleared when it still holds this map. A later load finds an empty slot and does
    // not dispose this map again.
    private void DisposeInstalledMap()
    {
        GameMap? map = _hexSpriteMap;
        if (map is null)
        {
            return;
        }

        TeardownSequence teardown = new();
        teardown.Step("dispose map", step: map.Dispose);
        teardown.Step("clear hex slot", step: () =>
        {
            if (_hexSpriteMap == map)
            {
                SetHexSpriteMap(null);
            }
        });
        teardown.Step("closed event", step: RaiseMapClosed);
        teardown.Finish();
    }

    // The world is gone and its listeners only let go of it. A failure of one is logged and refuses no load: the next
    // map is good, and a window that keeps an old object costs memory only.
    private void RaiseMapClosed()
    {
        foreach (EventHandler handler in Delegate.EnumerateInvocationList(HexSpriteMapClosed))
        {
            try
            {
                handler(this, e: EventArgs.Empty);
            }
            catch (Exception error) when (error is not (OutOfMemoryException or AccessViolationException))
            {
                HostLog.FallbackAtCallSite(Logger, error: error);
            }
        }
    }

    // The caller's list owns the player text. A null list is this load's own, and its first entry
    // becomes the located failure while the partial object still returns.
    private static FileLogRecord? RecordOwnedDrop(string fileName, GameProfile profile, string operation, List<DroppedObject>? owned)
        => owned is { Count: > 0 }
            ? FileBoundary.RecordDropped(fileName, profile: profile, operation: operation, dropped: owned[0])
            : null;

    // TAoWHSMap.ReadWrite assigns OnStreamError as the stream's error handler when the map loads
    // for editing. The tree load takes it as the load's handler (persistence-tree.md 7). Another
    // load has none, so a failed nested object is dropped and the load goes on.
    private static LoadErrorHandler? EditorErrorHandler(GameMap map)
    {
        return map is not StrategicMap strategicMap || !strategicMap.Status.Contains(HexSpriteMapStatuses.Editting)
            ? null
            : message => strategicMap.OnStreamError(message) ?? true;
    }

    // HSEngine.pas:5137
    // The preview records dropped objects with the same policy as the load. A caller that passes
    // a list owns the player text. A caller that passes none still gets the first drop as the
    // located failure, and the partial map still returns.
    public virtual (GameMap? Map, FileLogRecord? Record) CreatePreviewHsm(string fileName, GameProfile profile, ICollection<DroppedObject>? dropped = null)
        => PresentationSeedGuard.ProtectPreview(this, preview: () => CreatePreviewHsmCore(fileName, profile: profile, dropped: dropped, heldBytes: null));

    // The bytes are already in hand. The preview does not open the file.
    internal (GameMap? Map, FileLogRecord? Record) CreatePreviewHsm(byte[] bytes, string fileName, GameProfile profile)
        => PresentationSeedGuard.ProtectPreview(this, preview: () => CreatePreviewHsmCore(fileName, profile: profile, dropped: null, heldBytes: bytes));

    // A file of another map class throws, and the map is not disposed.
    internal (T? Value, FileLogRecord? Record) CreatePreviewHsm<T>(byte[] bytes, string fileName, GameProfile profile) where T : GameMap
    {
        (GameMap? map, FileLogRecord? record) = CreatePreviewHsm(bytes, fileName: fileName, profile: profile);
        return ((T?)map, record);
    }

    private (GameMap? Map, FileLogRecord? Record) CreatePreviewHsmCore(string fileName, GameProfile profile, ICollection<DroppedObject>? dropped, byte[]? heldBytes)
    {
        GameMap? result = null;
        FileLogRecord? recorded = null;
        Exception? surfaced = null;
        // A refused name is opened as typed, so the preview records the same failure as a refused open.
        string fullName;
        try
        {
            fullName = ExpandFileName(fileName);
        }
        catch (Exception error) when (error is ArgumentException or UnauthorizedAccessException or NotSupportedException or PathTooLongException)
        {
            fullName = fileName;
        }

        List<DroppedObject>? owned = null;
        ICollection<DroppedObject> drops = dropped ?? (owned = []);
        FileOutcome<GameFileTree> opened = heldBytes is null
            ? FileBoundary.Open(fullName, profile: profile, operation: "preview")
            : FileBoundary.Open(heldBytes, fileName: fullName, profile: profile, operation: "preview");
        if (opened is not FileOutcome<GameFileTree>.Worked { Value: var tree })
        {
            return (Map: null, Record: opened.Refusal);
        }

        try
        {
            result = CreateEngineObject<GameMap>(tree.ClassId, owner: this);
            result.FileName = ExpandFileName(fileName);
            Status |= HexSpriteEngineStatuses.LoadingHsm;
            try
            {
                ReadTree(tree, engineObject: result, progress: null, preview: true, dropped: drops);
                FailPreviewRead?.Invoke(result);
                recorded = RecordOwnedDrop(fullName, profile, operation: "preview", owned: owned);
            }
            catch (Exception error)
            {
                recorded = NoteTreeFailure(fullName, profile: profile, operation: "preview", error: error);
                DiscardFailedMap(result, installed: false);
                if (heldBytes is not null)
                {
                    surfaced = error;
                }

                result = null;
            }
            finally
            {
                Status &= ~HexSpriteEngineStatuses.LoadingHsm;
            }
        }
        catch (Exception error)
        {
            recorded = NoteTreeFailure(fullName, profile: profile, operation: "preview", error: error);
            HostLog.FallbackAtCallSite(Logger, error: error);
            if (heldBytes is not null)
            {
                surfaced = error;
            }
        }

        if (surfaced is not null)
        {
            ExceptionDispatchInfo.Capture(surfaced).Throw();
        }

        return (result, recorded);
    }

    // A file of another map class throws, and the map is not disposed.
    public (T? Value, FileLogRecord? Record) CreatePreviewHsm<T>(string fileName, GameProfile profile, ICollection<DroppedObject>? dropped = null) where T : GameMap
    {
        (GameMap? map, FileLogRecord? record) = CreatePreviewHsm(fileName, profile: profile, dropped: dropped);
        return ((T?)map, record);
    }

    // HSEngine.pas:5291
    // The tree of the map goes to the file boundary, which writes the document, so a failed
    // conversion or write keeps the old file (own-formats.md 4.2). The header's class is the
    // stored class of the map.
    public virtual void SaveHsm(string fileName, ProgressEvent? progress, GameProfile profile, string? resumeFileName = null, string? resumeSaveHash = null, Func<byte[], bool>? shouldReplace = null)
    {
        if (_hexSpriteMap is not null)
        {
            bool modified = _hexSpriteMap.Status.Contains(HexSpriteMapStatuses.Modified);
            Status |= HexSpriteEngineStatuses.SavingHsm;
            try
            {
                FileBoundary.Save(fileName, profile: profile, root: _hexSpriteMap, progress: progress, resumeFileName: resumeFileName, resumeSaveHash: resumeSaveHash, shouldReplace: shouldReplace);
            }
            catch
            {
                _hexSpriteMap.RestoreModified(modified);
                throw;
            }
            finally
            {
                Status &= ~HexSpriteEngineStatuses.SavingHsm;
            }

            if (resumeFileName is null)
            {
                Hooks.RaiseGameSaved(fileName);
            }
        }
    }

    // HSEngine.pas:5093
    public virtual void CloseHss()
    {
        EventHandler? handlers = HexSpriteSetClosing;
        EventChecks.AtMostOneHandler(handlers, owner: this, eventName: nameof(HexSpriteSetClosing));
        handlers?.Invoke(this, e: EventArgs.Empty);
        GamePack.Clear();
        HssFileName = "noname.hss";
    }

    // HSEngine.pas:4967
    public DelphiStringList GetHexSpriteSetFiles(string mask)
    {
        DelphiStringList files;
        void Search(string directory)
        {
            foreach (RtlFileEntry entry in Files.FindEntries(directory + mask, attributes: DelphiFiles.FileAttributeAnyFile & ~DelphiFiles.FileAttributeDirectory))
            {
                HssHeader header = default;
                // An own scenario set lists the 52-byte header of its validated image, or the header
                // taken from the document when that image cannot carry the set (own-formats.md 4.1).
                FileOutcome<byte[]> listed = FileBoundary.ListingHeader(directory + entry.Name, profile: GameProfile.ScenarioSet, count: 52);
                byte[] head = listed is FileOutcome<byte[]>.Worked { Value: var value } ? value : [];
                if (listed is FileOutcome<byte[]>.Refused { Record: var failure })
                {
                    if (failure.Report.Error is { } diagnostic)
                    {
                        HostLog.Error(Logger, text: diagnostic.ToString());
                    }

                    string sentence = FileErrorText.Sentence(failure.Report.Error, unknown: PortText.ScenarioSetNotRead);
                    DeferUserMessage(PortMessage.Format(PortText.ScenarioSetNotLoaded, arguments: [entry.Name, sentence]));
                }

                if (head.Length == 52)
                {
                    header = MemoryMarshal.Read<HssHeader>(head);
                }

                if (header.Id == "HSS\0")
                {
                    _ = files.Add($"{header.Name}|{directory}{entry.Name}");
                }
            }

            DelphiStringList directories = [];
            foreach (RtlFileEntry entry in Files.FindEntries($"{directory}*.*", attributes: DelphiFiles.FileAttributeDirectory))
            {
                if ((entry.Attribute & DelphiFiles.FileAttributeDirectory) != 0 && entry.Name != "." && entry.Name != "..")
                {
                    _ = directories.Add($"{directory}{entry.Name}\\");
                }
            }

            for (int i = 0, last = directories.Count - 1; i <= last; i++)
            {
                Search(directories[i]);
            }
        }

        files = [];
        Search(StartupDirectory);
        return files;
    }

    // HSEngine.pas:5024
    // The preflight raises before the current set is cleared (own-formats.md 2.7). It checked the
    // header and the CRC of an original, so the set loads through the tree of the validated
    // document. A caller that shows a record passes stored. This method tells that caller before
    // a throw leaves: the record a file error carries, or the drop of this set when a later step throws.
    public FileLogRecord? LoadHss(string fileName, bool edit, ProgressEvent? progress, GameProfile profile, Action<FileLogRecord>? stored = null)
    {
        // The previous set's files drop here. This set records its own as it loads.
        GameReadFailures.ClearSetFiles();
        FileLogRecord? recorded = null;
        try
        {
            GameFileTree tree = FileBoundary.OpenOrRaise(ExpandFileName(fileName), profile: profile);
            GamePack.Clear();
            // The name is read through the Delphi path routines, so it keeps the Delphi form
            // on every platform, as the startup directory does.
            HssFileName = ExpandFileName(fileName).Replace('/', '\\');
            Status |= HexSpriteEngineStatuses.LoadingHss;
            try
            {
                List<DroppedObject> owned = [];
                try
                {
                    ReadTree(tree, engineObject: GamePack, progress: progress, dropped: owned);
                }
                catch (ConversionException error)
                {
                    HssFileName = "noname.hss";
                    throw FileBoundary.TreeFailure(ExpandFileName(fileName), profile, error);
                }

                recorded = RecordOwnedDrop(ExpandFileName(fileName), profile, operation: "open", owned: owned);
                ActivateEngineObject(GamePack);
                IEngineAttachment.WalkRegisterWithControls(GamePack);
                IEngineAttachment.WalkRegisterWithControls(ControlNode);
                EventHandler? handlers = HexSpriteSetLoaded;
                EventChecks.AtMostOneHandler(handlers, owner: this, eventName: nameof(HexSpriteSetLoaded));
                handlers?.Invoke(this, e: EventArgs.Empty);
            }
            finally
            {
                Status &= ~HexSpriteEngineStatuses.LoadingHss;
            }

            return recorded;
        }
        catch (Exception error)
        {
            // A file error carries its record. A later step leaves the drop of this set.
            FileLogRecord? heard = error is GameFileErrorException fileError ? fileError.Record : recorded;
            if (heard is not null)
            {
                stored?.Invoke(heard);
            }

            throw;
        }
    }

    // HSEngine.pas:5060
    // The header names the set as the original header does, a short string of at most 40
    // characters. The file boundary writes the header and the tree of the set.
    public void SaveHss(string fileName, ProgressEvent? progress, GameProfile profile)
    {
        HssHeader header = default;
        if (GamePackOrNull is not null)
        {
            header.Name = GamePack.Name;
            string previousName = HssFileName;
            // The set refers to its files by the name of its own file, so the write needs the new
            // name. A save that fails puts the old one back. The name is read through the Delphi
            // path routines, so it keeps the Delphi form on every platform, as the startup
            // directory does.
            HssFileName = ExpandFileName(fileName).Replace('/', '\\');
            Status |= HexSpriteEngineStatuses.SavingHss;
            try
            {
                FileBoundary.Save(HssFileName, profile: profile, root: GamePack, progress: progress, headerName: header.Name);
            }
            catch
            {
                HssFileName = previousName;
                throw;
            }
            finally
            {
                Status &= ~HexSpriteEngineStatuses.SavingHss;
            }
        }
    }

    // HSEngine.pas:5171
    // A battle reads and checks the file every time. The city preview keeps the checked tree itself.
    public (GameMap? Map, FileLogRecord? Record) LoadHsmMap(string fileName, bool edit, ProgressEvent? progress, GameProfile profile, ICollection<DroppedObject>? dropped = null)
    {
        string fullName = ExpandFileName(fileName);
        List<DroppedObject>? owned = null;
        ICollection<DroppedObject> drops = dropped ?? (owned = []);
        FileOutcome<GameFileTree> opened = FileBoundary.Open(fullName, profile: profile);
        return opened is not FileOutcome<GameFileTree>.Worked { Value: var tree }
            ? (Map: null, Record: opened.Refusal)
            : InstallOpenedMap(fullName, profile, tree: tree, edit: edit, progress: progress, drops: drops, owned: owned);
    }

    // The map of a tree whose check has already passed. The caller owns the open.
    private (GameMap? Map, FileLogRecord? Record) InstallOpenedMap(string fullName, GameProfile profile, GameFileTree tree, bool edit, ProgressEvent? progress, ICollection<DroppedObject> drops, List<DroppedObject>? owned)
    {
        GameMap? result = null;
        FileLogRecord? error = null;
        FileLogRecord? ownDrop = null;
        try
        {
            result = CreateEngineObject<GameMap>(tree.ClassId, owner: null);
            result.FileName = fullName;
            Status |= HexSpriteEngineStatuses.LoadingHsm;
            if (edit)
            {
                result.Status |= HexSpriteMapStatuses.Editting;
            }

            try
            {
                result.SetProgressHandler(progress);
                ReadTree(tree, engineObject: result, progress: progress, onError: EditorErrorHandler(result), dropped: drops);
                FailMapActivation?.Invoke(result);
                ActivateEngineObject(result);
                result.SetProgressHandler(null);
                RaiseMapLoaded(result);
                ownDrop = RecordOwnedDrop(fullName, profile, operation: "open", owned: owned);
            }
            catch (Exception caught)
            {
                error = NoteTreeFailure(fullName, profile: profile, operation: "open", error: caught);
                DiscardFailedMap(result, installed: false);
                result = null;
            }
            finally
            {
                Status &= ~HexSpriteEngineStatuses.LoadingHsm;
            }
        }
        catch (Exception caught)
        {
            error = NoteTreeFailure(fullName, profile: profile, operation: "open", error: caught);
            HostLog.FallbackAtCallSite(Logger, error: caught);
        }

        // The error, else the drop of this file. A drop in the scenario set stays in the log.
        return (result, Record: error ?? ownDrop);
    }

    // A file of another map class throws, and the map is not disposed.
    public (T? Value, FileLogRecord? Record) LoadHsmMap<T>(string fileName, bool edit, ProgressEvent? progress, GameProfile profile, ICollection<DroppedObject>? dropped = null)
        where T : GameMap
    {
        (GameMap? map, FileLogRecord? record) = LoadHsmMap(fileName, edit: edit, progress: progress, profile: profile, dropped: dropped);
        return ((T?)map, record);
    }

    // Reads and activates a map beside the installed one. A failure disposes only the new map
    // and leaves the installed map in place. The loaded event waits for InstallReadMap.
    public virtual (GameMap? Map, FileLogRecord? Record) ReadGameBeside(string fileName, ProgressEvent? progress, GameProfile profile, ICollection<DroppedObject>? dropped = null, bool edit = false)
    {
        string fullName;
        try
        {
            fullName = ExpandFileName(fileName);
        }
        catch (Exception error) when (error is ArgumentException or UnauthorizedAccessException or NotSupportedException or PathTooLongException)
        {
            fullName = fileName;
        }

        List<DroppedObject>? owned = null;
        ICollection<DroppedObject> drops = dropped ?? (owned = []);
        // The file is opened before the installed map moves. A refusal comes back with the open.
        FileOutcome<GameFileTree> opened = FileBoundary.Open(fullName, profile: profile);
        return opened is FileOutcome<GameFileTree>.Worked { Value: var tree }
            ? ReadBesideInstalled(
                open: () => tree,
                fileName: fullName,
                profile: profile,
                dropped: drops,
                owned: owned,
                progress: progress,
                edit: edit,
                use: BesideRead.File)
            : (Map: null, Record: opened.Refusal);
    }

    // HSEngine.pas:5251
    // The stream holds an original map file (a map a network host sent) or the map's own document.
    // An image inflates and the original backend reads its root. A document is read through the
    // document backend, which keeps port-only state. A network map is an image.
    // A player-facing load passes a list for the objects the load goes on without (issue 384).
    // The read finishes beside the installed map. A failure leaves that map in place.
    public bool LoadHsmFromStream(Stream stream, bool edit, ProgressEvent? progress, ICollection<DroppedObject>? dropped = null)
    {
        List<DroppedObject>? owned = null;
        ICollection<DroppedObject> drops = dropped ?? (owned = []);
        string streamFile = Campaign != null && Campaign.FileName != null && Campaign.FileName.Length > 0 ? Campaign.FileName : "campaign-map";
        // A failure is already in the log. This caller hears only whether a map was installed.
        (GameMap? map, _) = ReadDetachedMap(stream, dropped: drops, fileName: streamFile, progress: progress, edit: edit);
        if (map is null)
        {
            return false;
        }

        InstallReadMap(map);
        // The caller hears only whether a map was installed. The drop stays in the log.
        _ = RecordOwnedDrop(streamFile, profile: GameProfile.WorldMap, operation: "open", owned: owned);
        return true;
    }

    // Reads a campaign map into a new object. For that read the new object is the current map,
    // so sign text-seen bits load, and activation runs there too. The installed map is current
    // again when this returns. A failure disposes only the new object and returns null. A
    // dropped child stays on the caller's list and the partial map returns.
    public (GameMap? Map, FileLogRecord? Record) ReadDetachedMap(NestedDocumentNode? document, ICollection<DroppedObject> dropped, string fileName, ProgressEvent? progress = null, bool edit = false)
        => ReadDetachedMap(open: () => OpenNestedMap(document), dropped: dropped, fileName: fileName, progress: progress, edit: edit);

    // The same read of a map that a stream holds.
    public (GameMap? Map, FileLogRecord? Record) ReadDetachedMap(Stream stream, ICollection<DroppedObject> dropped, string fileName, ProgressEvent? progress = null, bool edit = false)
        => ReadDetachedMap(open: () => OpenStreamMap(stream), dropped: dropped, fileName: fileName, progress: progress, edit: edit);

    private static GameFileTree OpenNestedMap(NestedDocumentNode? document)
        => document is null
            ? throw new ConversionException(new FormatDiagnostic(Codes.MissingMember, Message: PortText.CampaignWithoutMap))
            : GameBoundary.ReadNested(document);

    private static GameFileTree OpenStreamMap(Stream stream)
    {
        using CompressStream compressed = new();
        stream.Position = 0;
        compressed.LoadFromStream(stream, byteLimit: FormatLimits.Default.DecompressedBytes);
        byte[] payload = compressed.ToArray();
        // An own document is not an HSM image. CompressStream leaves those bytes unchanged.
        return GameFiles.IsOwnDocument(payload)
            ? ReadOwnMap(payload)
            : GameBoundary.ReadImageTree(payload, use: GameProfile.WorldMap);
    }

    private (GameMap? Map, FileLogRecord? Record) ReadDetachedMap(Func<GameFileTree> open, ICollection<DroppedObject> dropped, string fileName, ProgressEvent? progress, bool edit)
        => ReadBesideInstalled(
            open: open,
            fileName: fileName,
            profile: GameProfile.WorldMap,
            dropped: dropped,
            owned: null,
            progress: progress,
            edit: edit,
            use: BesideRead.Detached);

    // File stores the name, records an owned drop and logs an outer failure.
    // Detached is a campaign document or a setup stream, and it does none of those.
    private enum BesideRead
    {
        File,
        Detached,
    }

    // Files, a campaign map and a setup stream share this read. The new map is current while
    // sign text loads and activation runs. The installed map is put back before this returns,
    // and it is disposed only when the caller installs a map this read returned. Opening a
    // file stays outside this method, so a refused file never moves the installed map.
    private (GameMap? Map, FileLogRecord? Record) ReadBesideInstalled(
        Func<GameFileTree> open,
        string fileName,
        GameProfile profile,
        ICollection<DroppedObject> dropped,
        List<DroppedObject>? owned,
        ProgressEvent? progress,
        bool edit,
        BesideRead use)
    {
        GameMap? result = null;
        FileLogRecord? error = null;
        FileLogRecord? ownDrop = null;
        GameMap? previousMap = _hexSpriteMap;
        bool swapped = false;
        bool fileUse = use == BesideRead.File;
        try
        {
            GameFileTree tree = open();
            result = CreateEngineObject<GameMap>(tree.ClassId, owner: this);
            ResumeGameState.SetIdentity(result, identity: tree.GameIdentity ?? ResumeGameState.IdentityForFile(result, fileName));
            ResumeGameState.SetResumeName(result, fileName: tree.ResumeFileName);
            if (fileUse)
            {
                result.FileName = tree.ResumeFileName ?? fileName;
            }

            Status |= HexSpriteEngineStatuses.LoadingHsm;
            if (edit)
            {
                result.Status |= HexSpriteMapStatuses.Editting;
            }

            SetHexSpriteMap(result);
            swapped = true;
            try
            {
                result.SetProgressHandler(progress);
                ReadTree(tree, engineObject: result, progress: progress, onError: EditorErrorHandler(result), dropped: dropped);
                FailMapActivation?.Invoke(result);
                ActivateEngineObject(result);
                if (fileUse)
                {
                    result.SetProgressHandler(null);
                    ownDrop = RecordOwnedDrop(fileName, profile, operation: "open", owned: owned);
                }
            }
            catch (Exception caught)
            {
                error = NoteTreeFailure(fileName, profile: profile, operation: "open", error: caught);
                result?.SetProgressHandler(null);
                DiscardFailedMap(result, installed: false);
                result = null;
                RestoreInstalledMap(previousMap);
                swapped = false;
            }
            finally
            {
                result?.SetProgressHandler(null);
                Status &= ~HexSpriteEngineStatuses.LoadingHsm;
                if (result is not null)
                {
                    RestoreInstalledMap(previousMap);
                    swapped = false;
                }
            }
        }
        catch (Exception caught)
        {
            error = NoteTreeFailure(fileName, profile: profile, operation: "open", error: caught);
            if (swapped)
            {
                RestoreInstalledMap(previousMap);
            }

            DiscardFailedMap(result, installed: false);
            result = null;
            if (fileUse)
            {
                HostLog.FallbackAtCallSite(Logger, error: caught);
            }
        }

        // The error, else the drop of this file. A drop in the scenario set stays in the log.
        return (result, Record: error ?? ownDrop);
    }

    // A test points this at a throw so a map read fails after the new map is current and
    // before activation returns. Production leaves it null.
    internal Action<GameMap>? FailMapActivation { get; set; }

    // A test throws after a preview has collected drops, so the refusal stays the failure
    // record. Production leaves it null.
    internal Action<GameMap>? FailPreviewRead { get; set; }

    // Puts the map that was installed before a detached read back in place. The new map is not
    // disposed here. A non-strategic parked map clears the strategic copy. The failure log stays,
    // because this is not a game start or a game load.
    private void RestoreInstalledMap(GameMap? previousMap) => SetHexSpriteMap(previousMap);

    // A game start or a game load clears the per-game failure log. The next failure of a site
    // logs at error again. A detached read does not call this.
    internal void NoteInstalledGame()
    {
        HostLog.ResetCaughtFailureSites();
        DrawFault.ResetForGame();
    }

    // Installs a map that was read and activated beside the current one. CloseHsm raises the
    // closing event and disposes the installed map first, so a caller cannot install over a
    // live game and forget that close. Activation already ran, so a throw there never reaches
    // this method.
    public void InstallReadMap(GameMap map)
    {
        try
        {
            CloseHsm(null);
        }
        catch (Exception)
        {
            // CloseHsm threw before the new map was installed. Drop the new map. A dispose throw
            // has already cleared the hex slot. The new map can still be the combat map, and a
            // throw from the closing event leaves the old map in the hex slot.
            DiscardFailedMap(map, installed: false);
            throw;
        }

        SetHexSpriteMap(map);
        NoteInstalledGame();
        try
        {
            RaiseMapLoaded(map);
        }
        catch (Exception error) when (error is not (OutOfMemoryException or AccessViolationException))
        {
            // The map is already installed. The record names the file and the subscriber error.
            // The frame goes on with that map.
            string recordedFileName = map.FileName is { Length: > 0 } recordedName ? recordedName : "map";
            // The map stays installed. The record is logged and is not kept for a later reader.
            _ = FileBoundary.RecordLoadFailure(recordedFileName, profile: GameProfile.WorldMap, operation: "open", error: error);
        }
    }

    // HSEngine.pas:5316
    // The original compresses the image of the map into the stream of the campaign. The port keeps
    // the tree of the map, and the campaign file nests it.
    private NestedDocumentNode? WriteNestedMap(ProgressEvent? progress)
    {
        if (_hexSpriteMap is null)
        {
            return null;
        }

        Status |= HexSpriteEngineStatuses.SavingHsm;
        try
        {
            ObjectNode tree = TreeWriter.Write(_hexSpriteMap, factory: new EnginePersistableFactory(this, progress: progress));
            return GameBoundary.NestMap(tree, className: NameTable.Stored(_hexSpriteMap.GetType()));
        }
        finally
        {
            Status &= ~HexSpriteEngineStatuses.SavingHsm;
        }
    }

    private static GameFileTree ReadOwnMap(byte[] payload)
    {
        GameFileResult prepared = GameBoundary.PrepareLoad(payload, fileName: null, use: GameProfile.WorldMap, validators: FormatMapping.Validators);
        return !prepared.Succeeded
            ? throw new ConversionException(prepared.Report.Error ?? new FormatDiagnostic(Codes.Format, Message: PortText.CampaignMapRefused))
            : GameBoundary.ReadTree(prepared, use: GameProfile.WorldMap);
    }

    // HSEngine.pas:5341
    // Every caller derives the name (RELEASE.HSS, the set a map names), so the own sibling opens
    // first (own-formats.md 2.9).
    public FileLogRecord? InitializeHexSpriteSet(string fileName, ProgressEvent? progress, Action<FileLogRecord>? stored = null)
    {
        fileName = FileBoundary.ReadName(fileName);
        // The stored name went through ExpandFileName in LoadHss and SaveHss, in the
        // Delphi form. The candidate takes the same form before the compare. A raw
        // candidate names the set through the startup directory of the host root,
        // and a file system whose expanded form differs from that root (the layered
        // file system names its virtual drive) then misses the compare and loads
        // the set again in the middle of a map load.
        string candidate = ExpandFileName(fileName).Replace('/', '\\');
        return GamePackOrNull is null || CompareText(candidate, HssFileName) != 0
            ? LoadHss(fileName, edit: false, progress, profile: GameProfile.ScenarioSet, stored: stored)
            : null;
    }

    // HSEngine.pas:5354
    public GameMap NewHsm(int classId)
    {
        DisposeInstalledMap();
        SetHexSpriteMap(CreateEngineObject<GameMap>(classId, owner: this));
        // The new map is installed above.
        _hexSpriteMap!.Status |= HexSpriteMapStatuses.Editting;
        ActivateEngineObject(_hexSpriteMap);
        NoteInstalledGame();
        HexSpriteMapLoaded?.Invoke(this, e: new GameMapEventArgs(_hexSpriteMap));
        return _hexSpriteMap;
    }

    public HexSpriteEngineStatuses Status { get; private set; }
    public GameMap? HexSpriteMap { get => _hexSpriteMap; internal set => SetHexSpriteMap(value); }

    internal void SetHexSpriteMapWithoutCurrentMap(GameMap? value) => _hexSpriteMap = value;

    public string HexSpriteSetSearchPath { get; } = "";
    public string HssFileName { get; private set; } = "";
}
