// Translated from AoWSetup.pas.

using System.Globalization;
using Aow.Engine;
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Formats;
using Aow.Formats.Tree;
using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.Saves;
using Aow.Game.UI.Dialogs;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Rtl;
using static Aow.Rtl.DelphiAssert;
using static Aow.Rtl.DelphiMemory;
using static Aow.Rtl.DelphiStrings;
using static Aow.Rtl.DelphiTextCompare;
using static Aow.Rtl.PointerMemory;

namespace Aow.Game.Session;

public sealed class SetupControl : Component
{
    // The dialog that owns the control gives the engine. A construction test passes no dialog, and its control
    // runs nothing that reads the engine.
    private readonly GameEngine _engine;
    private readonly ISetupHost _host;
    private readonly ISetupTransport _transport;

    public SetupStatuses Status { get; set; }

    private SetupPhase _phase;

    public SetupSettings Settings { get; }
    public MemoryStream Stream { get; }

    private int _updateCount;

    public RemotePlayer RemotePlayer { get; }

    [Published]
    public event Event? SettingChanged;
    [Published]
    public event EventHandler? MapSetUp;
    [Published]
    public event Event? PlayerSetupCompleted;
    [Published]
    public event Event? SendingMaps;

    // AoWSetup.pas:448
    public override void Dispose()
    {
        // The owner disposes a control whose constructor threw, so these tests are live.
        Settings?.Dispose();
        RemotePlayer?.Dispose();
        Stream?.Dispose();
        base.Dispose();
    }

    // AoWSetup.pas:436
    public SetupControl(Component owner) : this(owner, host: SetupHost.Unattended, transport: SetupTransport.Unported)
    {
    }

    public SetupControl(Component owner, ISetupHost host, ISetupTransport transport) : base(owner)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
        // The engine of the dialog module that owns the control, as the original read the engine
        // global.
        _engine = (owner as UIModule)?.UI.Engine!;
        Settings = new SetupSettings(null) { Holder = _engine };
        RemotePlayer = new RemotePlayer(null)
        {
            Holder = _engine,
            RemoteId = 0,
            PreferredRace = null
        };
        Stream = new MemoryStream();
    }

    // AoWSetup.pas:461
    public void SendPackage(SetupPackage package, int recipient)
    {
        MemoryStream stream = new();
        try
        {
            if (!_engine.StoreEngineObject(stream, engineObject: package, progress: null))
            {
                _host.SendFailed();
                return;
            }
            _ = _transport.SendData(new ReadOnlyMemory<byte>(stream.GetBuffer(), start: 0, length: (int)stream.Length), recipient: PlayerId.FromInt32(recipient));
            int byteCount = (int)stream.Length;
            _engine.OutputDebugMessage(DebugChannel.NetworkEngine, text: $"SetupPackage Send (ID:{package.MessageId.ToString(CultureInfo.InvariantCulture)}/Size:{byteCount.ToString(CultureInfo.InvariantCulture)}) to {recipient.ToString(CultureInfo.InvariantCulture)}");
        }
        finally
        {
            stream.Dispose();
        }
    }

    // AoWSetup.pas:476
    public void SendMessage(SetupMessage message, EngineObject? engineObject, int param2, int param1, int recipient)
    {
        if (IsRemote)
        {
            SetupPackage package = new(null)
            {
                Holder = _engine,
                MessageId = (int)message
            };
            if (engineObject is not null)
            {
                package.Data = engineObject.Copy(_engine);
            }

            package.Param2 = param2;
            package.Param1 = param1;
            SendPackage(package, recipient);
            package.Dispose();
        }
    }

    // AoWSetup.pas:492
    public void SendHostMessage(SetupMessage message, EngineObject? engineObject, int param2, int param1)
    {
        if (IsRemote)
        {
            SetupPackage package = new(null)
            {
                Holder = _engine,
                MessageId = (int)message
            };
            if (engineObject is not null)
            {
                package.Data = engineObject.Copy(_engine);
            }

            package.Param2 = param2;
            package.Param1 = param1;
            if (!IsHost)
            {
                SendPackage(package, recipient: 0);
            }
            else
            {
                PackageReceived(package, senderId: RemotePlayer.RemoteId);
            }

            package.Dispose();
        }
    }

    // AoWSetup.pas:509
    public void DataReceived(object buffer, int byteCount, int senderId)
    {
        MemoryStream stream = new();
        stream.SetLength(byteCount);
        Move(BufferBytes(buffer)[..byteCount], destination: stream.GetBuffer().AsSpan(0, length: byteCount), count: byteCount);
        stream.Position = 0;
        try
        {
            EngineObject? engineObject = _engine.RetrieveEngineObject(stream, progress: null);
            if (engineObject is SetupPackage package)
            {
                int streamByteCount = (int)stream.Length;
                _engine.OutputDebugMessage(DebugChannel.NetworkEngine, text: $"SetupPackage Received (ID:{package.MessageId.ToString(CultureInfo.InvariantCulture)}/Size:{streamByteCount.ToString(CultureInfo.InvariantCulture)}) from {senderId.ToString(CultureInfo.InvariantCulture)}");
                PackageReceived(package, senderId);
            }

            engineObject?.Dispose();
        }
        catch (Exception error)
        {
            // { Original swallows the exception and frees the stream again below. }
            HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
            stream.Dispose();
        }

        stream.Dispose();
    }

    // AoWSetup.pas:530
    public bool ValidateCompatibleVersion(int version)
    {
        int major = (_engine.Version & -65_536) >>> 16;
        version = (version & -65_536) >>> 16;
        return major == version;
    }

    // AoWSetup.pas:537
    public void ConnectPlayer(RemotePlayer player)
    {
        if (_phase == SetupPhase.SetupPlayers && (ValidateCompatibleVersion(player.Version) || RemotePlayer.RemoteId == player.RemoteId))
        {
            if (Settings.RemotePlayers.IndexOfRemoteId(player.RemoteId) == -1)
            {
                player = player.Copy<RemotePlayer>(_engine);
                player.Name = ValidatePlayerName(player.Name);
                player.MapValidation = MapValidationInfo.Unknown;
                player.SetOwner(Settings.RemotePlayers);
                UpdateSettings();
            }
        }
        else
        {
            if (player.Version >>> 24 == 1 && (player.Version >>> 16).TruncateToByte() <= 10)
            {
                _host.EjectPlayer(player.RemoteId);
            }
            else
            {
                SendMessage(param1: _engine.MinorVersion, message: SetupMessage.IncompatibleVersion, engineObject: null, param2: _engine.MajorVersion, recipient: player.RemoteId);
            }
        }
    }

    // AoWSetup.pas:556
    public void DisconnectPlayer(int remoteId)
    {
        int remotePlayerIndex = Settings.RemotePlayers.IndexOfRemoteId(remoteId);
        if (remotePlayerIndex != -1)
        {
            int settingsIndex = Settings.IndexOfRemoteId(remoteId);
            if (settingsIndex != -1)
            {
                ResetPlayerSettings(PlayerId.FromInt32(settingsIndex));
            }

            Settings.RemotePlayers[remotePlayerIndex].Dispose();
            UpdateSettings();
        }
    }

    // AoWSetup.pas:569
    public void UpdatePlayer(RemotePlayer player)
    {
        int remotePlayerIndex = Settings.RemotePlayers.IndexOfRemoteId(player.RemoteId);
        if (remotePlayerIndex != -1)
        {
            Settings.RemotePlayers[remotePlayerIndex].Assign(player, _engine);
            Settings.RemotePlayers[remotePlayerIndex].Name = "";
            string validatePlayerName = ValidatePlayerName(player.Name);
            Settings.RemotePlayers[remotePlayerIndex].Name = validatePlayerName;
            _ = UpdatePreferredRaces();
            UpdateSettings();
        }
    }

    // AoWSetup.pas:583
    public bool CanSetHostRemoteId(int remoteId)
    {
        if (IsHost && remoteId != Settings.HostRemoteId)
        {
            int remotePlayerIndex = Settings.RemotePlayers.IndexOfRemoteId(remoteId);
            return remotePlayerIndex != -1 && Settings.RemotePlayers[remotePlayerIndex].MapValidation == MapValidationInfo.Valid;
        }
        else
        {
            return false;
        }
    }

    // AoWSetup.pas:594
    public void SetHostRemoteId(int remoteId)
    {
        if (CanSetHostRemoteId(remoteId))
        {
            Settings.HostRemoteId = remoteId;
            if (IsRemote)
            {
                SendMessage(SetupMessage.Settings, engineObject: Settings, 0, 0, recipient: 0);
            }

            SettingChanged?.Invoke(this);
        }
    }

    // AoWSetup.pas:604
    public void ValidateMap()
    {
        if (!IsEmpty(Settings.MapName) && RemotePlayer.MapValidation != MapValidationInfo.Valid)
        {
            MapValidationInfo validation;
            if (_engine.GamePack.HssCrc == Settings.SetCrc)
            {
                // The client looks up the host's map by name, its own document first (own-formats.md 2.9).
                // A missing file is an invalid map and is not opened.
                string fileName = FileBoundary.ReadName(_engine.StartupDirectory + Settings.MapName);
                validation = RtlHost.Files.FileExists(fileName)
                    ? FileBoundary.ImageCrc32(fileName, profile: GameProfile.WorldMap) is FileOutcome<int>.Worked { Value: var crc } && crc == Settings.MapCrc
                        ? MapValidationInfo.Valid
                        : MapValidationInfo.InvalidMap
                    : MapValidationInfo.InvalidMap;
            }
            else
            {
                validation = MapValidationInfo.Invalid;
            }

            bool isStreamValid = validation == MapValidationInfo.InvalidMap && Stream.Length != 0;
            if (isStreamValid)
            {
                isStreamValid = EngineServices.GetCrc32(size: (int)Stream.Length, buffer: Stream.GetBuffer()) == Settings.MapCrc;
            }

            if (isStreamValid)
            {
                validation = MapValidationInfo.Valid;
            }

            if (validation != RemotePlayer.MapValidation)
            {
                RemotePlayer.MapValidation = validation;
                SendHostMessage(SetupMessage.UpdatePlayer, engineObject: RemotePlayer, 0, 0);
            }
        }
    }

    // AoWSetup.pas:627
    public void PackageReceived(SetupPackage package, int senderId)
    {
        int remotePlayerIndex;
        switch (SetupMessage.FromWire(package.MessageId))
        {
            case SetupMessage.ConnectPlayer:
                // Message id 1 carries a remote player in Data, and the cast stays.
                // The sender puts the player into the package.
                ConnectPlayer((RemotePlayer)package.Data!);
                break;
            case SetupMessage.DisconnectPlayer:
                if (IsHost)
                {
                    DisconnectPlayer(package.Param2);
                }

                break;
            case SetupMessage.UpdatePlayer:
                if (IsHost)
                {
                    // Message id 3 carries a remote player in Data, and the cast stays.
                    // The sender puts the player into the package.
                    UpdatePlayer((RemotePlayer)package.Data!);
                }

                break;
            case SetupMessage.Settings:
                if (!IsHost && _phase == SetupPhase.SetupPlayers)
                {
                    // The host puts its settings into the package.
                    Settings.Assign(package.Data!, _engine);
                    remotePlayerIndex = Settings.RemotePlayers.IndexOfRemoteId(RemotePlayer.RemoteId);
                    if (remotePlayerIndex != -1)
                    {
                        RemotePlayer playerForName = Settings.RemotePlayers[remotePlayerIndex];
                        RemotePlayer.Name = playerForName.Name;
                        RemotePlayer playerForRace = Settings.RemotePlayers[remotePlayerIndex];
                        RemotePlayer.PreferredRace = playerForRace.PreferredRace;
                        RemotePlayer playerForValidation = Settings.RemotePlayers[remotePlayerIndex];
                        RemotePlayer.MapValidation = playerForValidation.MapValidation;
                        if (RemotePlayer.MapValidation == MapValidationInfo.Unknown)
                        {
                            ValidateMap();
                        }
                    }

                    SettingChanged?.Invoke(this);
                }

                break;
            case SetupMessage.LoadMap:
                if (!IsHost)
                {
                    // The host puts its settings into the package.
                    Settings.Assign(package.Data!, _engine);
                    remotePlayerIndex = Settings.RemotePlayers.IndexOfRemoteId(RemotePlayer.RemoteId);
                    if (remotePlayerIndex != -1)
                    {
                        RemotePlayer playerForName = Settings.RemotePlayers[remotePlayerIndex];
                        RemotePlayer.Name = playerForName.Name;
                        RemotePlayer playerForRace = Settings.RemotePlayers[remotePlayerIndex];
                        RemotePlayer.PreferredRace = playerForRace.PreferredRace;
                        RemotePlayer playerForValidation = Settings.RemotePlayers[remotePlayerIndex];
                        RemotePlayer.MapValidation = playerForValidation.MapValidation;
                        if (RemotePlayer.MapValidation == MapValidationInfo.Unknown)
                        {
                            ValidateMap();
                        }

                        SettingChanged?.Invoke(this);

                        LoadMap();
                    }
                }

                break;
            case SetupMessage.LeaderCustomized:
                if (IsHost)
                {
                    // Message 8 carries the customized leader in Data. The id selects the class, and the cast stays.
                    // The sender puts the leader into the package.
                    LeaderCustomized(PlayerId.FromOriginal(package.Param2), leader: (Leader)package.Data!);
                }

                break;
            case SetupMessage.MapLoaded:
                if (IsHost)
                {
                    SetPlayerMapLoaded(PlayerId.FromInt32(package.Param2));
                }

                break;
            case SetupMessage.SetupMap:
                if (!IsHost)
                {
                    // The host puts its settings into the package.
                    Settings.Assign(package.Data!, _engine);
                    SetupMap();
                }

                break;
            case SetupMessage.SendingMaps:
                if (!IsHost)
                {
                    _phase = SetupPhase.SendMap;
                    SendingMaps?.Invoke(this);
                }

                break;
            case SetupMessage.MapReceived:
                if (IsHost && ValidateSendMap())
                {
                    SendMessage(SetupMessage.LoadMap, engineObject: Settings, 0, 0, recipient: 0);
                    LoadMap();
                }

                break;
            case SetupMessage.IncompatibleVersion:
                if (!IsHost)
                {
                    _host.CloseIncompatibleSession(package.Param2, minorVersion: package.Param1);
                }

                break;
            default:
                break;
        }
    }

    // AoWSetup.pas:683
    public void LoadMap()
    {
        _phase = SetupPhase.LoadMap;
        _host.LoadMap(_engine.StartupDirectory + Settings.MapName);
    }

    // AoWSetup.pas:689
    public bool ValidateSendMap()
    {
        int settingsIndex = Settings.FindLastIndex(setting =>
        {
            if (setting.Behavior.PlayerType != PlayerType.Human || !IsRemote || setting.Behavior.Flags == RemotePlayer.RemoteId)
            {
                return false;
            }

            int remotePlayerIndex = Settings.RemotePlayers.IndexOfRemoteId(setting.Behavior.Flags);
            return remotePlayerIndex != -1
                && Settings.RemotePlayers[remotePlayerIndex].MapValidation == MapValidationInfo.InvalidMap
                && setting.Behavior.Flags != 0;
        });
        int remoteId = settingsIndex >= 0 ? Settings[settingsIndex].Behavior.Flags : 0;
        if (remoteId != 0)
        {
            // The host sends the map's engine image, the bytes FMapCRC covers and LoadHSMfromStream
            // reads (own-formats.md 4.1). A document the original image cannot carry has no image.
            // LoadOrRaise refuses it through the packet profile, and this sends nothing.
            MemoryStream stream;
            try
            {
                stream = GameEngine.ImageStream(FileBoundary.LoadOrRaise(_engine.StartupDirectory + Settings.MapName, profile: GameProfile.WorldMap));
            }
            catch (GameFileErrorException)
            {
                _host.SendFailed();
                return false;
            }
            try
            {
                int byteCount = (int)stream.Length;
                _transport.SendMap(new ReadOnlyMemory<byte>(stream.GetBuffer(), start: 0, length: byteCount), recipient: PlayerId.FromInt32(remoteId));
            }
            finally
            {
                stream.Dispose();
            }

            return false;
        }
        else
        {
            return true;
        }
    }

    // AoWSetup.pas:715
    public void SendMap()
    {
        _phase = SetupPhase.SendMap;
        SendingMaps?.Invoke(this);

        SendMessage(SetupMessage.SendingMaps, engineObject: Settings, 0, 0, recipient: 0);
        if (ValidateSendMap())
        {
            SendMessage(SetupMessage.LoadMap, engineObject: Settings, 0, 0, recipient: 0);
            LoadMap();
        }
    }

    // AoWSetup.pas:727
    public void MapReceived(object buffer, int byteCount)
    {
        if (!IsHost)
        {
            Stream.SetLength(byteCount);
            Move(BufferBytes(buffer)[..byteCount], destination: Stream.GetBuffer().AsSpan(0, length: byteCount), count: byteCount);
            ValidateMap();
            SendHostMessage(SetupMessage.MapReceived, engineObject: RemotePlayer, 0, 0);
        }
    }

    // AoWSetup.pas:738
    public void SetPlayerMapLoaded(PlayerId playerIndex)
    {
        if (IsHost)
        {
            PlayerSetupSettings setting = Settings[playerIndex.Value];
            Settings[playerIndex.Value].Status = setting.Status | PlayerSetupStatuses.Loaded;
            if (!ValidateSetupMap())
            {
                UpdateSettings();
            }
        }
    }

    // AoWSetup.pas:747
    public void ReportMapLoaded()
    {
        if (Settings.MapDay != 0 || !Settings.CustomizeLeaders)
        {
            _phase = SetupPhase.Synchronize;
            _host.Synchronize();
        }

        if (IsRemote)
        {
            int settingsIndex = Settings.IndexOfRemoteId(RemotePlayer.RemoteId);
            if (IsHost)
            {
                SetPlayerMapLoaded(PlayerId.FromInt32(settingsIndex));
            }
            else
            {
                SendHostMessage(SetupMessage.MapLoaded, engineObject: null, settingsIndex, 0);
            }
        }
        else
        {
            foreach (PlayerSetupSettings? setupSettings in Settings)
            {
                if (setupSettings.Behavior.PlayerType == PlayerType.Human)
                {
                    PlayerSetupSettings? setting = setupSettings;
                    setupSettings.Status = setting.Status | PlayerSetupStatuses.Loaded;
                }
            }

            if (!ValidateSetupMap())
            {
                UpdateSettings();
            }
        }

        if (Settings.MapDay == 0 && Settings.CustomizeLeaders)
        {
            _ = CustomizeLeaders();
        }
    }

    // AoWSetup.pas:768
    public void LeaderCustomized(PlayerId? index, Leader leader)
    {
        if (IsHost)
        {
            Settings[PlayerIdExtensions.ToOriginal(index)].Leader.Assign(leader, _engine);
            PlayerSetupSettings setting = Settings[PlayerIdExtensions.ToOriginal(index)];
            Settings[PlayerIdExtensions.ToOriginal(index)].Status = setting.Status | PlayerSetupStatuses.LeaderCustomized;
            if (!ValidateSetupMap())
            {
                UpdateSettings();
            }
        }
    }

    // AoWSetup.pas:777
    public bool CustomizeLeaders()
    {
        _phase = SetupPhase.CustomizeLeaders;
        int settingsIndex = Settings.FindIndex(setting =>
            setting.Behavior.PlayerType == PlayerType.Human
            && (!IsRemote || setting.Behavior.Flags == RemotePlayer.RemoteId)
            && !setting.Status.Contains(PlayerSetupStatuses.LeaderCustomized));
        bool found = settingsIndex >= 0;

        if (found)
        {
            CustomizeLeaderControl leaderControl = new(null)
            {
                Holder = _engine,
                SetupControl = this,
                PlayerIndex = PlayerId.FromOriginal(settingsIndex),
            };
            PlayerSetupSettings settingForRace = Settings[settingsIndex];
            leaderControl.Items.Add(settingForRace.Race);
            PlayerSetupSettings settingForLeader = Settings[settingsIndex];
            leaderControl.Leader.Assign(settingForLeader.Leader, _engine);
            PlayerSetupSettings setting = Settings[settingsIndex];
            leaderControl.OriginalLeader.Assign(setting.Leader, _engine);
            if (IsRemote)
            {
                leaderControl.Leader.HeroName = RemotePlayer.Name;
                leaderControl.OriginalLeader.HeroName = RemotePlayer.Name;
            }

            if (!Settings.LeadersOnMap)
            {
                leaderControl.Mode = (LeaderSetupModes)(ulong)(leaderControl.Mode & ~LeaderSetupModes.Settings);
            }

            _host.CustomizeLeader(leaderControl);
        }
        else
        {
            _phase = SetupPhase.Synchronize;
            _host.Synchronize();
        }

        return found;
    }

    // AoWSetup.pas:817
    public void LeaderCustomized(CustomizeLeaderControl control)
    {
        if (!IsHost)
        {
            SendHostMessage(SetupMessage.LeaderCustomized, engineObject: control.OriginalLeader, PlayerIdExtensions.ToOriginal(control.PlayerIndex), 0);
            Settings[PlayerIdExtensions.ToOriginal(control.PlayerIndex)].Leader.Assign(control.OriginalLeader, _engine);
        }
        else
        {
            LeaderCustomized(control.PlayerIndex, leader: control.OriginalLeader);
        }

        if (Status.Contains(SetupStatuses.Busy))
        {
            PlayerSetupSettings setting = Settings[PlayerIdExtensions.ToOriginal(control.PlayerIndex)];
            Settings[PlayerIdExtensions.ToOriginal(control.PlayerIndex)].Status = setting.Status | PlayerSetupStatuses.LeaderCustomized;
            _ = CustomizeLeaders();
        }
    }

    // AoWSetup.pas:830
    public void ListPlayerCommunicationControlInfo(PlayerCommunicationControl playerCommunicationControl)
    {
        for (int playerNumber = 0, last = playerCommunicationControl.Count - 1; playerNumber <= last; playerNumber++)
        {
            PlayerCommunicationSettings? settings = playerCommunicationControl.Players[playerNumber];
            string message = $"Player ({playerNumber.ToString(CultureInfo.InvariantCulture)}) at system:{settings.SystemId.ToString(CultureInfo.InvariantCulture)} CM:";
            switch (playerCommunicationControl.Players[playerNumber].ConnectionMode)
            {
                case ConnectionMode.Global:
                    message += "Global";
                    break;
                case ConnectionMode.Local:
                    message += "Local";
                    break;
                case ConnectionMode.Remote:
                    message += "Remote";
                    break;
                default:
                    break;
            }

            _engine.OutputDebugMessage(DebugChannel.NetworkEngine, text: message);
        }
    }

    // AoWSetup.pas:844
    public void RemoveIndependentPlayers()
    {
        for (int i = _engine.StrategicMap.Players.Count - 1; i >= 1; i--)
        {
            Player? player = _engine.StrategicMap.Players[i];
            if (player.PlayerType == PlayerType.Independent)
            {
                for (int j = player.Structures.Count - 1; j >= 0; j--)
                {
                    player.Structures[j].SetPlayer(PlayerId.Independent);
                }

                for (int j = player.Armies.GetCount() - 1; j >= 0; j--)
                {
                    player.Armies[j].SetPlayer(PlayerId.Independent);
                }

                // ValidateLeader gave the player a leader when the map was read.
                player.Leader!.SetOwner(null);
                player.Status = PlayerStatus.Terminated;
            }
        }
    }

    // AoWSetup.pas:847
    public void SetupMap()
    {
        _phase = SetupPhase.SetupMap;
        for (int i = 0, last = Settings.Count - 1; i <= last; i++)
        {
            PlayerSetupSettings settingForPlayerId = Settings[i];
            Player? mapPlayer = _engine.StrategicMap.Players[(sbyte)PlayerIdExtensions.ToOriginal(settingForPlayerId.PlayerId)];
            mapPlayer.PlayerType = Settings[i].Behavior.PlayerType;
            mapPlayer.Behavior = (PlayerBehavior)Settings[i].BehaviorMode;
            if (Settings.ConnectionType == PlayerConnectionType.Email)
            {
                if (CompareText(b: _engine.Registry.ReadLocalEmailAddress(), a: Settings[i].EmailAddress) != 0)
                {
                    PlayerSetupSettings setting = Settings[i];
                    mapPlayer.PbemSettings.EmailGame.EmailAddress = setting.EmailAddress;
                    mapPlayer.PbemSettings.EmailGame.Name = Settings.EmailGameName;
                }
                else
                {
                    PlayerSetupSettings setting = Settings[i];
                    EmailGame emailGame = _engine.EmailGames.CreateEmailGame(Settings.EmailGameName, setting.EmailAddress);
                    mapPlayer.PbemSettings.SetGame(emailGame);
                }
            }

            if (Settings.MapDay == 0)
            {
                // ValidateLeader gave the player a leader when the map was read.
                mapPlayer.Leader!.UpdateFromLibraryBegin();
                try
                {
                    PlayerSetupSettings setting = Settings[i];
                    mapPlayer.Leader.Assign(setting.Leader, _engine);
                }
                finally
                {
                    // Assign failure clears the mode too (deviations.md section 111).
                    mapPlayer.Leader.UpdateFromLibraryEnd();
                }
            }

            if (IsRemote)
            {
                if (Settings[i].Behavior.PlayerType == PlayerType.Human && (Settings.MapDay != 0 || !Settings.CustomizeLeaders))
                {
                    PlayerSetupSettings setting = Settings[i];
                    int index = Settings.RemotePlayers.IndexOfRemoteId(setting.Behavior.Flags);
                    if (index != -1)
                    {
                        RemotePlayer player = Settings.RemotePlayers[index];
                        // ValidateLeader gave the player a leader when the map was read.
                        mapPlayer.Leader!.HeroName = player.Name;
                    }
                }
            }
        }

        StrategicMap strategicMap = _engine.StrategicMap;
        strategicMap.ConnectionType = Settings.ConnectionType;
        if (IsRemote)
        {
            RemotePlayerCommunicationControl remotePlayerCommunicationControl = new(_engine,
                sendData: (data, systemId) => _transport.SendData(data, recipient: PlayerId.FromInt32(systemId)));
            remotePlayerCommunicationControl.Setup(strategicMap.Players.Count, localSystemId: RemotePlayer.RemoteId);
            remotePlayerCommunicationControl.SetConnectionMode(0, mode: ConnectionMode.Global);
            remotePlayerCommunicationControl.SetSystemId(0, systemId: RemotePlayer.RemoteId);
            for (int i = 0, last = Settings.Count - 1; i <= last; i++)
            {
                if (Settings[i].Behavior.PlayerType != PlayerType.Human)
                {
                    remotePlayerCommunicationControl.SetConnectionMode((sbyte)PlayerIdExtensions.ToOriginal(Settings[i].PlayerId), mode: ConnectionMode.Global);
                    remotePlayerCommunicationControl.SetSystemId((sbyte)PlayerIdExtensions.ToOriginal(Settings[i].PlayerId), systemId: RemotePlayer.RemoteId);
                }
                else
                {
                    if (Settings[i].Behavior.Flags == RemotePlayer.RemoteId)
                    {
                        remotePlayerCommunicationControl.SetConnectionMode((sbyte)PlayerIdExtensions.ToOriginal(Settings[i].PlayerId), mode: ConnectionMode.Local);
                    }
                    else
                    {
                        remotePlayerCommunicationControl.SetConnectionMode((sbyte)PlayerIdExtensions.ToOriginal(Settings[i].PlayerId), mode: ConnectionMode.Remote);
                    }

                    PlayerSetupSettings setting = Settings[i];
                    remotePlayerCommunicationControl.SetSystemId((sbyte)PlayerIdExtensions.ToOriginal(Settings[i].PlayerId), systemId: setting.Behavior.Flags);
                }
            }

            _ = _engine.StrategicMap.PlayerCommunicator.ActivatePlayerCommunicationControl(remotePlayerCommunicationControl);
            ListPlayerCommunicationControlInfo(remotePlayerCommunicationControl);
        }
        else
        {
            LocalPlayerCommunicationControl localPlayerCommunicationControl = new(_engine);
            localPlayerCommunicationControl.Setup(_engine.StrategicMap.Players.Count);
            localPlayerCommunicationControl.SetConnectionMode(PlayerId.Independent, mode: ConnectionMode.Global);
            for (int i = 0, last = Settings.Count - 1; i <= last; i++)
            {
                if (Settings[i].Behavior.PlayerType == PlayerType.Human)
                {
                    localPlayerCommunicationControl.SetConnectionMode(PlayerId.FromInt32((sbyte)PlayerIdExtensions.ToOriginal(Settings[i].PlayerId)), mode: ConnectionMode.Local);
                }
                else
                {
                    localPlayerCommunicationControl.SetConnectionMode(PlayerId.FromInt32((sbyte)PlayerIdExtensions.ToOriginal(Settings[i].PlayerId)), mode: ConnectionMode.Global);
                }
            }

            _ = _engine.StrategicMap.PlayerCommunicator.ActivatePlayerCommunicationControl(localPlayerCommunicationControl);
            ListPlayerCommunicationControlInfo(localPlayerCommunicationControl);
        }

        if (Settings.MapDay == 0)
        {
            StrategicMap engineStrategicMap = _engine.StrategicMap;
            engineStrategicMap.InitialRandomSeed = Settings.RandomSeed;
            engineStrategicMap.FixedLeaders = Settings.LeadersOnMap;
            engineStrategicMap.AlliedVictory = Settings.AlliedVictory;
            engineStrategicMap.SetExplorationEnabled(Settings.ExplorationEnabled);
            _engine.StrategicMap.SetFogEnabled(true);
        }

        StrategicMap dayLimitStrategicMap = _engine.StrategicMap;
        dayLimitStrategicMap.DayLimit = Settings.DayLimit;
        dayLimitStrategicMap.TurnTime = Settings.TurnTime;
        dayLimitStrategicMap.VictoryMode = Settings.TacticalBattleAvailability;
        dayLimitStrategicMap.LeadersFixed = Settings.CustomizeLeaders;
        dayLimitStrategicMap.StartingGame = Settings.AlwaysViewTacticalBattle;
        RemoveIndependentPlayers();
        _engine.StrategicMap.SetupPlayerControl(Settings.PlayMode, connection: Settings.ConnectionType);
        if (MapSetUp is not null)
        {
            try
            {
                MapSetUp(this, e: EventArgs.Empty);
            }
            catch (Exception error)
            {
                HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
            }
        }

        Reset();
        try
        {
            _host.StartGame();
        }
        catch (Exception error)
        {
            HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
        }
    }

    // AoWSetup.pas:858
    public bool ValidateSetupMap()
    {
        bool result;
        if (IsHost)
        {
            result = true;
            int index = Settings.Count;
            while (result && index != 0)
            {
                index -= 1;
                if (Settings[index].Behavior.PlayerType == PlayerType.Human)
                {
                    result = Settings[index].Status.Contains(PlayerSetupStatuses.Loaded) && (!Settings.CustomizeLeaders || Settings[index].Status.Contains(PlayerSetupStatuses.LeaderCustomized));
                }
            }

            if (result)
            {
                SendMessage(SetupMessage.SetupMap, engineObject: Settings, 0, 0, recipient: 0);
                SetupMap();
            }
        }
        else
        {
            return false;
        }

        return result;
    }

    // AoWSetup.pas:879
    public void UpdateSettings()
    {
        if (_updateCount == 0 && IsHost)
        {
            _updateCount += 1;
            try
            {
                if (IsRemote)
                {
                    SendMessage(SetupMessage.Settings, engineObject: Settings, 0, 0, recipient: 0);
                }

                SettingChanged?.Invoke(this);
            }
            finally
            {
                _updateCount -= 1;
            }
        }
    }

    // AoWSetup.pas:898
    public bool IsRemote => Status.Contains(SetupStatuses.Remote);

    // AoWSetup.pas:902
    public bool IsHost => Settings.HostRemoteId == RemotePlayer.RemoteId;

    // AoWSetup.pas:906
    public void Reset()
    {
        _phase = SetupPhase.Idle;
        Status = SetupStatuses.None;
        RemotePlayer.Name = "";
        RemotePlayer.MapValidation = MapValidationInfo.Unknown;
        RemotePlayer.PreferredRace = null;
        Settings.Reset();
        Stream.Clear();
    }

    // AoWSetup.pas:920
    public string PlayerName => RemotePlayer.Name;

    // AoWSetup.pas:932
    public int? PreferredRace => RemotePlayer.PreferredRace;

    // AoWSetup.pas:936
    public void SetPreferredRace(int raceIndex)
    {
        // The combo stores any race as -1, and TruncateToByte of that value is the stored 255.
        int? race = raceIndex is < 0 or byte.MaxValue ? null : raceIndex;
        if (race != RemotePlayer.PreferredRace)
        {
            RemotePlayer.PreferredRace = race;
            SendHostMessage(SetupMessage.UpdatePlayer, engineObject: RemotePlayer, 0, 0);
        }
    }

    // AoWSetup.pas:1276
    public void ResetPlayerSettings(PlayerId index)
    {
        Assert(IsHost, message: "", file: "AoWSetup.pas", line: 1278);
        if (!IsRemote)
        {
            if (Settings[index.Value].OriginalBehavior.PlayerType != PlayerType.Human)
            {
                PlayerSetupSettings setting = Settings[index.Value];
                Settings[index.Value].Behavior = setting.OriginalBehavior;
            }
            else
            {
                Settings[index.Value].Behavior = s_cpuBehavior;
            }
        }
        else
        {
            Settings[index.Value].Behavior = s_freeBehavior;
        }

        PlayerSetupSettings settingForStatus = Settings[index.Value];
        Settings[index.Value].Status = settingForStatus.Status & ~PlayerSetupStatuses.Forced;
    }

    // AoWSetup.pas:1289
    public bool UpdatePreferredRaces()
    {
        Assert(IsHost, message: "", file: "AoWSetup.pas", line: 1292);
        bool needsAnotherPass = true;
        bool result = false;
        while (needsAnotherPass)
        {
            needsAnotherPass = false;
            for (int i = 0, last = Settings.RemotePlayers.Count - 1; i <= last; i++)
            {
                int? preferredRace = Settings.RemotePlayers[i].PreferredRace;
                int oldIndex;
                if (preferredRace is { } raceIndex)
                {
                    int targetIndex = Settings.IndexOfRace(raceIndex.TruncateToByte());
                    if (targetIndex != -1 && Settings[targetIndex].Behavior.Flags == 0 && (Settings[targetIndex].Status & (PlayerSetupStatuses.Fixed | PlayerSetupStatuses.Forced)) == PlayerSetupStatuses.None)
                    {
                        RemotePlayer playerForRemoteId = Settings.RemotePlayers[i];
                        oldIndex = Settings.IndexOfRemoteId(playerForRemoteId.RemoteId);
                        if (oldIndex == -1 || !Settings[oldIndex].Status.Contains(PlayerSetupStatuses.Forced))
                        {
                            if (oldIndex != -1)
                            {
                                ResetPlayerSettings(PlayerId.FromInt32(oldIndex));
                                needsAnotherPass = true;
                            }

                            PlayerSetupSettings targetSettings = Settings[targetIndex];
                            RemotePlayer player = Settings.RemotePlayers[i];
                            targetSettings.Behavior = targetSettings.Behavior with { PlayerType = PlayerType.Human, Flags = player.RemoteId };
                            result = true;
                        }
                    }
                }
                else
                {
                    RemotePlayer player = Settings.RemotePlayers[i];
                    oldIndex = Settings.IndexOfRemoteId(player.RemoteId);
                    if (oldIndex != -1 && !Settings[oldIndex].Status.Contains(PlayerSetupStatuses.Forced))
                    {
                        ResetPlayerSettings(PlayerId.FromInt32(oldIndex));
                        needsAnotherPass = true;
                    }
                }
            }
        }

        return result;
    }

    // AoWSetup.pas:944
    public void ListAvailablePlayers(DelphiStringCollection list)
    {
        if (IsRemote)
        {
            _ = list.Add(_engine.TranslateResourceString(GameTables.PlayerTypeTexts[(int)PlayerType.Free]));
            for (int i = 0, last = Settings.RemotePlayers.Count - 1; i <= last; i++)
            {
                _ = list.Add(Settings.RemotePlayers[i].Name);
            }

            _ = list.Add(_engine.TranslateResourceString(GameTables.PlayerTypeTexts[(int)PlayerType.Cpu1]));
            _ = list.Add(_engine.TranslateResourceString(GameTables.PlayerTypeTexts[(int)PlayerType.Cpu2]));
            _ = list.Add(_engine.TranslateResourceString(GameTables.PlayerTypeTexts[(int)PlayerType.Cpu3]));
            _ = list.Add(_engine.TranslateResourceString(GameTables.PlayerTypeTexts[(int)PlayerType.Cpu4]));
            _ = list.Add(_engine.TranslateResourceString(GameTables.PlayerTypeTexts[(int)PlayerType.Cpu5]));
            _ = list.Add(_engine.TranslateResourceString(GameTables.PlayerTypeTexts[(int)PlayerType.Independent]));
        }
        else
        {
            _ = list.Add(_engine.TranslateResourceString(GameTables.PlayerTypeTexts[(int)PlayerType.Human]));
            _ = list.Add(_engine.TranslateResourceString(GameTables.PlayerTypeTexts[(int)PlayerType.Cpu1]));
            _ = list.Add(_engine.TranslateResourceString(GameTables.PlayerTypeTexts[(int)PlayerType.Cpu2]));
            _ = list.Add(_engine.TranslateResourceString(GameTables.PlayerTypeTexts[(int)PlayerType.Cpu3]));
            _ = list.Add(_engine.TranslateResourceString(GameTables.PlayerTypeTexts[(int)PlayerType.Cpu4]));
            _ = list.Add(_engine.TranslateResourceString(GameTables.PlayerTypeTexts[(int)PlayerType.Cpu5]));
            _ = list.Add(_engine.TranslateResourceString(GameTables.PlayerTypeTexts[(int)PlayerType.Independent]));
        }
    }

    // AoWSetup.pas:970
    public string ValidatePlayerName(string name)
    {
        DelphiStringList list = [];
        ListAvailablePlayers(list);
        bool done = false;
        string result = name;
        while (!done)
        {
            int index = 0;
            bool isUnique = true;
            while (index != list.Count && isUnique)
            {
                isUnique = CompareText(result, list[index]) != 0;
                index += 1;
            }

            if (!isUnique)
            {
                // An empty name takes the no-digit arm and gains the shipped suffix 2 (deviations.md section 106).
                result = result.Length != 0 && result[^1] is >= '1' and <= '8'
                    ? Copy(result, index: 1, count: result.Length - 1) + (Cp1252.Byte(result[^1]) + 1 - Cp1252.Byte('0')).ToString(CultureInfo.InvariantCulture)
                    : $"{result}2";
            }
            else
            {
                done = true;
            }
        }
        return result;
    }

    // AoWSetup.pas:995
    // The player with this name: a remote player first, and then a kind of player. Null is an unknown name.
    public SetupPlayerBehavior? PlayerNameToPlayerId(string name)
    {
        for (int index = Settings.RemotePlayers.Count - 1; index >= 0; index--)
        {
            RemotePlayer player = Settings.RemotePlayers[index];
            if (CompareText(player.Name, name) == 0)
            {
                return new SetupPlayerBehavior(PlayerType: PlayerType.Human, Flags: player.RemoteId);
            }
        }

        for (PlayerType playerType = PlayerType.Human; playerType <= PlayerType.Cpu5; playerType++)
        {
            if (CompareText(name, _engine.TranslateResourceString(GameTables.PlayerTypeTexts[(int)playerType])) == 0)
            {
                return new SetupPlayerBehavior(playerType, Flags: 0);
            }
        }

        return null;
    }

    // AoWSetup.pas:1027
    public bool IsPlayerSetupValid()
    {
        bool hasHuman = false;
        int playerCount = 0;
        bool result = Settings.Count != 0;
        int settingsIndex = Settings.Count;
        while (result && settingsIndex != 0)
        {
            settingsIndex -= 1;
            result = Settings[settingsIndex].Behavior.PlayerType != PlayerType.Free;
            PlayerSetupSettings settingForBehavior = Settings[settingsIndex];
            if (settingForBehavior.Behavior.PlayerType == PlayerType.Human || settingForBehavior.Behavior.PlayerType.Rules.IsComputerPlayer)
            {
                playerCount += 1;
            }

            hasHuman = hasHuman || Settings[settingsIndex].Behavior.PlayerType == PlayerType.Human;
            if (result && Settings[settingsIndex].Behavior.PlayerType == PlayerType.Human && IsRemote)
            {
                PlayerSetupSettings setting = Settings[settingsIndex];
                int remotePlayerIndex = Settings.RemotePlayers.IndexOfRemoteId(setting.Behavior.Flags);
                bool isMapChecked = remotePlayerIndex != -1;
                if (isMapChecked)
                {
                    RemotePlayer player = Settings.RemotePlayers[remotePlayerIndex];
                    isMapChecked = player.MapValidation is MapValidationInfo.InvalidMap or MapValidationInfo.Valid;
                }

                result = isMapChecked;
            }
        }

        return result && hasHuman && playerCount > 1;
    }

    // AoWSetup.pas:1048
    public bool AreAllMapsValid()
    {
        int settingsIndex = Settings.Count;
        bool result = true;
        while (result && settingsIndex != 0)
        {
            settingsIndex -= 1;
            result = true;
            if (result && Settings[settingsIndex].Behavior.PlayerType == PlayerType.Human && IsRemote)
            {
                PlayerSetupSettings setting = Settings[settingsIndex];
                int remotePlayerIndex = Settings.RemotePlayers.IndexOfRemoteId(setting.Behavior.Flags);
                if (remotePlayerIndex != -1)
                {
                    result = Settings.RemotePlayers[remotePlayerIndex].MapValidation == MapValidationInfo.Valid;
                }
            }
        }

        return result;
    }

    // AoWSetup.pas:1064
    public bool PlayerSetupDone()
    {
        if (IsHost && IsPlayerSetupValid())
        {
            PlayerSetupCompleted?.Invoke(this);

            if (IsRemote)
            {
                // A host that throws aborts the loop here, as the throwing handler it replaces did.
                for (int i = Settings.RemotePlayers.Count - 1; i >= 0; i--)
                {
                    RemotePlayer playerForRemoteId = Settings.RemotePlayers[i];
                    if (Settings.IndexOfRemoteId(playerForRemoteId.RemoteId) == -1)
                    {
                        RemotePlayer player = Settings.RemotePlayers[i];
                        _host.EjectPlayer(player.RemoteId);

                        // The ejection can take the player out of the list, so this test is live.
                        Settings.RemotePlayers.ItemOrNull(i)?.Dispose();
                    }
                }
            }

            if (AreAllMapsValid())
            {
                SendMessage(SetupMessage.LoadMap, engineObject: Settings, 0, 0, recipient: 0);
                LoadMap();
            }
            else
            {
                SendMap();
            }

            return true;
        }
        else
        {
            return false;
        }
    }

    // AoWSetup.pas:1085
    public void SetPlayerBehavior(int index, byte behaviorMode)
    {
        if (IsHost && behaviorMode != Settings[index].BehaviorMode)
        {
            Settings[index].BehaviorMode = behaviorMode;
            UpdateSettings();
        }
    }

    // AoWSetup.pas:1093
    public void SetExplorationEnabled(bool explorationEnabled)
    {
        if (IsHost && explorationEnabled != Settings.ExplorationEnabled && Settings.MapDay == 0)
        {
            Settings.ExplorationEnabled = explorationEnabled;
            UpdateSettings();
        }
    }

    // AoWSetup.pas:1101
    public void SetLeadersOnMap(bool leadersOnMap)
    {
        if (IsHost && leadersOnMap != Settings.LeadersOnMap && Settings.MapDay == 0)
        {
            Settings.LeadersOnMap = leadersOnMap;
            UpdateSettings();
        }
    }

    // AoWSetup.pas:1109
    public void SetTacticalBattleAvailability(TacticalCombatAvailability tacticalBattleAvailability)
    {
        if (IsHost && tacticalBattleAvailability != Settings.TacticalBattleAvailability)
        {
            Settings.TacticalBattleAvailability = tacticalBattleAvailability;
            UpdateSettings();
        }
    }

    // AoWSetup.pas:1117
    public void SetAlwaysViewTacticalBattle(bool alwaysViewTacticalBattle)
    {
        if (IsHost && alwaysViewTacticalBattle != Settings.AlwaysViewTacticalBattle)
        {
            Settings.AlwaysViewTacticalBattle = alwaysViewTacticalBattle;
            UpdateSettings();
        }
    }

    // AoWSetup.pas:1125
    public void SetAlliedVictory(bool alliedVictory)
    {
        if (IsHost && alliedVictory != Settings.AlliedVictory && Settings.MapDay == 0)
        {
            Settings.AlliedVictory = alliedVictory;
            UpdateSettings();
        }
    }

    // AoWSetup.pas:1133
    public void SetCustomizeLeaders(bool customizeLeaders)
    {
        if (IsHost && customizeLeaders != Settings.CustomizeLeaders && Settings.MapDay == 0)
        {
            Settings.CustomizeLeaders = customizeLeaders;
            UpdateSettings();
        }
    }

    // AoWSetup.pas:1141
    public void SetTurnLimitation(int dayLimit)
    {
        if (IsHost && dayLimit != Settings.DayLimit)
        {
            Settings.DayLimit = dayLimit;
            UpdateSettings();
        }
    }

    // AoWSetup.pas:1149
    public void SetTurnTimeLimitation(int turnTime)
    {
        if (IsHost && turnTime != Settings.TurnTime)
        {
            Settings.TurnTime = turnTime;
            UpdateSettings();
        }
    }

    // AoWSetup.pas:1157
    public void SetPlayerId(int index, in SetupPlayerBehavior behavior, bool isForced)
    {
        if (IsHost)
        {
            int playerIndex = index;
            if (Settings[playerIndex].Behavior.PlayerType == behavior.PlayerType && Settings[playerIndex].Behavior.Flags == behavior.Flags)
            {
                return;
            }

            if (behavior.Flags != 0 && Settings.RemotePlayers.IndexOfRemoteId(behavior.Flags) == -1)
            {
                return;
            }

            int settingsIndex;
            if (!IsRemote && Settings.PlayMode == PlayMode.Simultaneous && behavior.PlayerType == PlayerType.Human)
            {
                settingsIndex = 0;
                int last = Settings.Count - 1;
                for (; settingsIndex <= last; settingsIndex += 1)
                {
                    if (Settings[settingsIndex].Behavior.PlayerType == PlayerType.Human)
                    {
                        ResetPlayerSettings(PlayerId.FromInt32(settingsIndex));
                    }
                }
            }

            if (IsRemote && behavior.PlayerType == PlayerType.Human && behavior.Flags != 0)
            {
                settingsIndex = Settings.IndexOfRemoteId(behavior.Flags);
                if (settingsIndex != -1)
                {
                    ResetPlayerSettings(PlayerId.FromInt32(settingsIndex));
                }
            }

            ResetPlayerSettings(PlayerId.FromInt32(playerIndex));
            Settings[playerIndex].Behavior = behavior;
            if (isForced && behavior.PlayerType != PlayerType.Free)
            {
                PlayerSetupSettings setting = Settings[playerIndex];
                Settings[playerIndex].Status = setting.Status | PlayerSetupStatuses.Forced;
            }
            else
            {
                PlayerSetupSettings setting = Settings[playerIndex];
                Settings[playerIndex].Status = setting.Status & ~PlayerSetupStatuses.Forced;
            }

            _ = UpdatePreferredRaces();
            UpdateSettings();
        }
    }

    // AoWSetup.pas:1182
    public void SetPlayMode(PlayMode playMode)
    {
        if (IsHost && playMode != Settings.PlayMode)
        {
            Settings.PlayMode = playMode;
            if (!IsRemote && playMode == PlayMode.Simultaneous)
            {
                bool isFirst = true;
                for (int index = 0, last = Settings.Count - 1; index <= last; index++)
                {
                    if (Settings[index].Behavior.PlayerType == PlayerType.Human)
                    {
                        if (!isFirst)
                        {
                            ResetPlayerSettings(PlayerId.FromInt32(index));
                        }

                        isFirst = false;
                    }
                }
            }

            UpdateSettings();
        }
    }

    // AoWSetup.pas:1209
    // Each record this pick stores is told to the caller as it is stored. A throw in the host
    // branch still leaves the caller holding the last one.
    public bool PickMap(string fileName, Action<FileLogRecord> stored)
    {
        List<DroppedObject> dropped = [];
        string fullName = _engine.StartupDirectory + fileName;
        (StrategicMap? preview, FileLogRecord? recorded) = _engine.CreatePreviewHsm<StrategicMap>(fullName, profile: GameProfile.WorldMap, dropped: dropped);
        if (recorded is not null)
        {
            stored(recorded);
        }

        try
        {
            // A drop is recorded when the preview exists, or when the read stored nothing. A throw
            // that already recorded a refusal keeps that record.
            if (dropped.Count > 0 && (preview is not null || recorded is null))
            {
                stored(FileBoundary.RecordDropped(fullName, profile: GameProfile.WorldMap, operation: "preview", dropped: dropped[0]));
            }

            if (IsHost && preview is not null && (!_engine.Demo || preview.ShowAllPlayers) && preview.ConnectionType != PlayerConnectionType.Email)
            {
                // A throw in the set load tells its record before the throw leaves this pick.
                FileLogRecord? setRecord = _engine.InitializeHexSpriteSet(_engine.StartupDirectory + preview.HssFileName, progress: null, stored: stored);
                if (setRecord is not null)
                {
                    stored(setRecord);
                }

                // A damaged dictionary throws here and leaves the settings of the last map.
                preview.TranslateLeaderNames();
                _engine.Random.Randomize();
                Settings.Clear();
                Settings.MapName = fileName;
                Settings.MapDay = preview.Day;
                Settings.FileName = preview.MapName;
                // The map CRC covers the engine image, so an own copy and its original agree (own-formats.md 4.1).
                // A document with no image uses the canonical document bytes, as ImageCrc32 states.
                FileOutcome<int> crcOutcome = FileBoundary.ImageCrc32(_engine.StartupDirectory + fileName, profile: GameProfile.WorldMap);
                int fileCrc = crcOutcome is FileOutcome<int>.Worked { Value: var crc } ? crc : 0;
                if (crcOutcome.Refusal is { } refused)
                {
                    stored(refused);
                }

                Settings.MapCrc = fileCrc;
                Settings.SetCrc = _engine.GamePack.HssCrc;
                Settings.RandomSeed = _engine.Random.Seed;
                Settings.VictoryCondition = ((int)preview.VictoryCondition).TruncateToByte();
                if (preview.Day != 0)
                {
                    Settings.LeadersOnMap = preview.FixedLeaders;
                    Settings.AlliedVictory = preview.AlliedVictory;
                    Settings.TurnTime = preview.TurnTime;
                    Settings.DayLimit = preview.DayLimit;
                    Settings.AlwaysViewTacticalBattle = preview.StartingGame;
                    Settings.TacticalBattleAvailability = preview.VictoryMode;
                }

                bool isFirstHuman = true;
                RemotePlayer.PreferredRace = null;
                RemotePlayer.MapValidation = MapValidationInfo.Valid;
                for (int i = 0, last = Settings.RemotePlayers.Count - 1; i <= last; i++)
                {
                    Settings.RemotePlayers[i].PreferredRace = null;
                    Settings.RemotePlayers[i].MapValidation = Settings.RemotePlayers[i].RemoteId == RemotePlayer.RemoteId
                        ? MapValidationInfo.Valid
                        : MapValidationInfo.Unknown;
                }

                for (int playerNumber = 1, last = preview.Players.Count - 1; playerNumber <= last; playerNumber++)
                {
                    Player? player = preview.Players[playerNumber];
                    if (player.Status != PlayerStatus.Terminated)
                    {
                        PlayerSetupSettings settings = new(Settings)
                        {
                            PlayerId = PlayerId.FromOriginal((byte)playerNumber),
                            Race = RaceNumber.ToOriginal(player.PlayerRace)
                        };
                        settings.Leader.Assign(player.LeaderSetup, _engine);
                        settings.BehaviorMode = ((int)player.Behavior).TruncateToByte();
                        if (player.Participating)
                        {
                            settings.Status |= PlayerSetupStatuses.Fixed;
                        }

                        if (IsRemote && !player.Participating)
                        {
                            settings.Behavior = settings.Behavior with { PlayerType = PlayerType.Free };
                            settings.OriginalBehavior = settings.OriginalBehavior with { PlayerType = PlayerType.Free };
                        }
                        else
                        {
                            settings.Behavior = settings.Behavior with { PlayerType = player.PlayerType };
                            settings.OriginalBehavior = settings.OriginalBehavior with { PlayerType = player.PlayerType };
                            if (player.PlayerType == PlayerType.Human)
                            {
                                if (!isFirstHuman)
                                {
                                    settings.Behavior = settings.Behavior with { PlayerType = PlayerType.Cpu1 };
                                }

                                isFirstHuman = false;
                            }
                        }
                    }
                }

                UpdateSettings();
                return true;
            }

            return false;
        }
        finally
        {
            // The original leaks rejected maps and any exception path (deviations.md sections 107 and 109).
            preview?.Dispose();
        }
    }

    // AoWSetup.pas:1216
    public void EjectPlayer(int remoteId)
    {
        if (IsHost && IsRemote && remoteId != 0)
        {
            int remotePlayerIndex = Settings.RemotePlayers.IndexOfRemoteId(remoteId);
            if (remotePlayerIndex != -1)
            {
                Settings.RemotePlayers[remotePlayerIndex].Dispose();
                _host.EjectPlayer(remoteId);

                int settingsIndex = Settings.IndexOfRemoteId(remoteId);
                if (settingsIndex != -1)
                {
                    ResetPlayerSettings(PlayerId.FromInt32(settingsIndex));
                    _ = UpdatePreferredRaces();
                }

                UpdateSettings();
            }
        }
    }

    // AoWSetup.pas:1236
    public bool BeginHosting(string name, PlayerConnectionType mode, int remoteId)
    {
        Reset();
        _phase = SetupPhase.SetupPlayers;
        Settings.HostRemoteId = remoteId;
        Settings.ConnectionType = mode;
        Settings.PlayMode = mode switch
        {
            PlayerConnectionType.Email => PlayMode.Turn,
            PlayerConnectionType.Local or PlayerConnectionType.Network or _ => PlayMode.Simultaneous,
        };
        string validatePlayerName = ValidatePlayerName(name);
        RemotePlayer.Name = validatePlayerName;
        RemotePlayer.RemoteId = remoteId;
        RemotePlayer.PreferredRace = null;
        RemotePlayer.Version = _engine.Version;

        Status |= SetupStatuses.Busy;
        if (remoteId != 0)
        {
            ConnectPlayer(RemotePlayer);
            Status |= SetupStatuses.Remote;
        }

        return true;
    }

    // AoWSetup.pas:1264
    public bool SetupUser(string name, int remoteId)
    {
        Reset();
        RemotePlayer.Name = name;
        RemotePlayer.RemoteId = remoteId;
        RemotePlayer.PreferredRace = null;
        RemotePlayer.Version = _engine.Version;
        Status |= SetupStatuses.Busy | SetupStatuses.Remote;
        SendHostMessage(SetupMessage.ConnectPlayer, engineObject: RemotePlayer, 0, 0);
        _phase = SetupPhase.SetupPlayers;
        return true;
    }

    private static readonly SetupPlayerBehavior s_cpuBehavior = new(PlayerType: PlayerType.Cpu1, Flags: 0);

    private static readonly SetupPlayerBehavior s_freeBehavior = new(PlayerType: PlayerType.Free, Flags: 0);

    public enum SetupPhase : byte
    {
        Idle = 0, SetupPlayers = 1, CustomizeLeaders = 2, SendMap = 3, LoadMap = 4, Synchronize = 5, SetupMap = 6
    }

    public delegate void Event(SetupControl setupControl);
}
