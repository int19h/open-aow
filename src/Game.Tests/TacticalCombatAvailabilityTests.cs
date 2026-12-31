using Aow.Game.Audio;
using Aow.Game.Combat;
using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.Events;
using Aow.Game.Layout;
using Aow.Game.Net;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;

namespace Aow.Game.Tests;

/// <summary>
/// The tactical combat box of a hosted game and the network reader that offers those battles.
/// ScenarioSetup fills TacticalCombatComboBox only while SetupControl.IsRemote is set.
/// ArmyCombatMoveTokenEvent.SetupCombat reads VictoryMode for a network game.
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class TacticalCombatAvailabilityTests
{
    private sealed class RecordingHost(List<string> log) : ISetupHost
    {
        public void LoadMap(string fileName) => log.Add($"LoadMap:{fileName}");

        public void CustomizeLeader(CustomizeLeaderControl control) => log.Add($"CustomizeLeader:{PlayerIdExtensions.ToOriginal(control.PlayerIndex)}");

        public void CloseIncompatibleSession(int majorVersion, int minorVersion) => log.Add($"CloseIncompatibleSession:{majorVersion}:{minorVersion}");

        public void StartGame() => log.Add("StartGame");

        public void Synchronize() => log.Add("Synchronize");

        public void EjectPlayer(int remoteId) => log.Add($"EjectPlayer:{remoteId}");

        public void SendFailed() => log.Add("SendFailed");
    }

    private sealed class RecordingTransport(List<string> log) : ISetupTransport
    {
        public void SendMap(ReadOnlyMemory<byte> image, PlayerId recipient) => log.Add($"SendMap:{recipient}:{image.Length}");

        public bool SendData(ReadOnlyMemory<byte> data, PlayerId recipient)
        {
            log.Add($"SendData:{recipient}:{data.Length}");
            return true;
        }
    }

    private static SetupControl Host(List<string> log, PlayerConnectionType mode, int remoteId)
    {
        SetupEvents events = new(new UIContext(EngineFixture.Engine));
        SetupControl control = new(events, host: new RecordingHost(log), transport: new RecordingTransport(log));
        Assert.True(control.BeginHosting(name: "Host", mode: mode, remoteId: remoteId));
        control.Settings.MapName = "islands.hsm";
        return control;
    }

    // Loads the dialog the way the game does, over the graphics, the fonts, General and the title window.
    // Execute reads the title window's main window, so the title window has to carry its layout.
    private static void WithScenarioSetup(Action<ScenarioSetup> body)
    {
        string previousImagePath = ImageLibraries.BaseImageLibraryPath;
        Action<string> previousMessage = LegacyApplication.MessageHandler;
        SoundSystem? previousSound = AudioHost.SoundSystem;
        SongPlayer? previousSongs = AudioHost.SongPlayer;
        UIContext ui = new(EngineFixture.Engine);
        ScenarioSetup? setup = null;
        try
        {
            LegacyApplication.MessageHandler = _ => { };
            ImageLibraries.BaseImageLibraryPath = EngineFixture.Root + Path.DirectorySeparatorChar;
            AudioHost.SoundSystem = null;
            AudioHost.SongPlayer = new SongPlayer();
            LayoutSession session = new();
            _ = ui.Load(session, module: new UIGraphics());
            _ = ui.Load(session, module: new UIFonts());
            _ = ui.Load(session, module: new General(ui));
            _ = ui.Load(session, module: new TitleWindow(ui));
            setup = ui.Load(session, module: new ScenarioSetup(ui));
            // Execute reads the connection name from the dialog's own setup events.
            _ = ui.Add(new SetupEvents(ui) { DirectPlay = new GDPlay() });
            body(setup);
        }
        finally
        {
            setup?.Dispose();
            ui.Find<SetupEvents>()?.Dispose();
            ui.Find<TitleWindow>()?.Dispose();
            ui.Find<General>()?.Dispose();
            ImageLibraries.BaseImageLibraryPath = previousImagePath;
            LegacyApplication.MessageHandler = previousMessage;
            AudioHost.SoundSystem = previousSound;
            AudioHost.SongPlayer = previousSongs;
        }
    }

    private static void Choose(ComboBox box, int index)
    {
        box.Selected = index;
        box.RaiseChange();
    }

    [Fact]
    public void HostedSetupShowsTheTacticalCombatBoxAndTheChoiceReachesTheStartedMap()
    {
        using NetworkTroopHoldTests.NetworkWorld world = new(PlayMode.Turn, seatedPlayer: PlayerId.Player1);
        List<string> log = [];
        using SetupControl control = Host(log, mode: PlayerConnectionType.Network, remoteId: NetworkTroopHoldTests.NetworkWorld.LocalSystemId);
        control.Settings.MapDay = world.Map.Day;
        control.Settings.TacticalBattleAvailability = TacticalCombatAvailability.Always;
        world.Map.VictoryMode = TacticalCombatAvailability.Never;

        WithScenarioSetup(setup =>
        {
            setup.Execute(control);

            ComboBox box = setup.TacticalCombatComboBox;
            Assert.True(box.Visible);
            Assert.True(setup.TacticalCombatLabel.Visible);
            Assert.Equal(3, box.Items.Count);
            Assert.Equal("Never", box.Items[0]);
            Assert.Equal("Between Humans", box.Items[1]);
            Assert.Equal("Always", box.Items[2]);
            Assert.Equal((int)TacticalCombatAvailability.Never, IntegerObjects.ObjectToInt(box.Items.Objects[0]));
            Assert.Equal((int)TacticalCombatAvailability.BetweenHumans, IntegerObjects.ObjectToInt(box.Items.Objects[1]));
            Assert.Equal((int)TacticalCombatAvailability.Always, IntegerObjects.ObjectToInt(box.Items.Objects[2]));
            Assert.Equal((int)TacticalCombatAvailability.Always, box.Selected);
            Assert.Equal(TacticalCombatAvailability.Always, control.Settings.TacticalBattleAvailability);

            Choose(box, index: (int)TacticalCombatAvailability.Never);
            Assert.Equal(TacticalCombatAvailability.Never, control.Settings.TacticalBattleAvailability);
            Choose(box, index: (int)TacticalCombatAvailability.BetweenHumans);
            Assert.Equal(TacticalCombatAvailability.BetweenHumans, control.Settings.TacticalBattleAvailability);
            Choose(box, index: (int)TacticalCombatAvailability.Always);
            Assert.Equal(TacticalCombatAvailability.Always, control.Settings.TacticalBattleAvailability);

            control.SetupMap();
            Assert.Equal(TacticalCombatAvailability.Always, world.Map.VictoryMode);
            Assert.Contains("StartGame", collection: log);
        });
    }

    [Fact]
    public void LocalSetupHidesTheTacticalCombatBox()
    {
        using NetworkTroopHoldTests.NetworkWorld world = new(PlayMode.Turn, seatedPlayer: PlayerId.Player1);
        List<string> log = [];
        using SetupControl control = Host(log, mode: PlayerConnectionType.Local, remoteId: 0);
        control.Settings.MapDay = world.Map.Day;
        Assert.False(control.IsRemote);

        WithScenarioSetup(setup =>
        {
            setup.Execute(control);

            Assert.False(setup.TacticalCombatComboBox.Visible);
            Assert.False(setup.TacticalCombatLabel.Visible);
            Assert.Equal(0, setup.TacticalCombatComboBox.Items.Count);
        });
    }

    [Fact]
    public void NetworkReaderOffersTacticalBattlesFromTheThreeAvailabilityValues()
    {
        (PlayerType Attacker, PlayerType Defender)[] pairs =
        [
            (PlayerType.Human, PlayerType.Human),
            (PlayerType.Human, PlayerType.Cpu3),
            (PlayerType.Cpu3, PlayerType.Human),
            (PlayerType.Cpu3, PlayerType.Cpu3),
        ];
        TacticalCombatAvailability[] values =
        [
            TacticalCombatAvailability.Never,
            TacticalCombatAvailability.BetweenHumans,
            TacticalCombatAvailability.Always,
        ];

        foreach (TacticalCombatAvailability availability in values)
        {
            foreach ((PlayerType attacker, PlayerType defender) in pairs)
            {
                // The human who answers sits at this machine, so an offer posts the request here.
                PlayerId seated = attacker == PlayerType.Human ? PlayerId.Player1 : PlayerId.Player2;
                using NetworkTroopHoldTests.NetworkWorld world = new(PlayMode.Turn, seatedPlayer: seated);
                world.SetCombatResolveMode(GameSettings.CombatResolveMode.Choose);
                world.Map.RequestCombatType = false;
                world.Map.VictoryMode = availability;
                world.Map.Players[PlayerId.Player1].PlayerType = attacker;
                world.Map.Players[PlayerId.Player2].PlayerType = defender;
                world.Map.Players[PlayerId.Player1].DiplomaticRelations.SetDiplomaticRelation(PlayerId.Player2, relation: DiplomaticRelation.War);
                world.Map.Players[PlayerId.Player2].DiplomaticRelations.SetDiplomaticRelation(PlayerId.Player1, relation: DiplomaticRelation.War);
                _ = world.PlaceArmy(x: 2, y: 2, player: PlayerId.Player1);
                _ = world.PlaceArmy(x: 3, y: 2, player: PlayerId.Player2);

                CombatTypeRequestEventLog? request = null;
                void Capture(object? sender, ExecuteEventLogEventArgs args)
                {
                    if (args.Info.Log is CombatTypeRequestEventLog captured)
                    {
                        request = captured;
                    }
                }

                world.Map.ExecutingEventLog += Capture;
                try
                {
                    ArmyHexSprite sprite = world.Field(2, 2).FindArmyHexSprite()!;
                    MovePath path = [];
                    _ = path.AddMapCoordinate(3, 2, mapLevel: 0);
                    _ = path.AddMapCoordinate(2, 2, mapLevel: 0);
                    ArmyCombatMoveTokenEvent move = new(null) { Holder = EngineFixture.Engine };
                    string label = $"{availability} {attacker} against {defender}";
                    Assert.True(move.Setup(sprite, units: TroopSelection.All(sprite.Army), path: path, mode: ArmyMoveModes.None), userMessage: label);
                    move.SetupCombat();

                    // An offer finishes the move and waits on the request, so the mode comes back as CancelCombat
                    // and the type stays unset. A battle that is not offered stays on the fast path.
                    ArmyCombatMoveTokenEventMode mode = (ArmyCombatMoveTokenEventMode)MemberNames.Field(typeof(ArmyCombatMoveTokenEvent), name: "_combatMode")!.GetValue(move)!;
                    CombatType type = (CombatType)MemberNames.Field(typeof(ArmyCombatMoveTokenEvent), name: "_combatType")!.GetValue(move)!;
                    if (Offered(availability, attacker: attacker, defender: defender))
                    {
                        Assert.Equal(ArmyCombatMoveTokenEventMode.CancelCombat, mode);
                        Assert.Equal(CombatType.None, type);
                        Assert.NotNull(request);
                        Assert.Equal(PlayerId.Player1, request.AttackerPlayer);
                        Assert.Equal(PlayerId.Player2, request.DefenderPlayer);
                    }
                    else
                    {
                        Assert.Null(request);
                        Assert.Equal(ArmyCombatMoveTokenEventMode.SetupReady, mode);
                        Assert.Equal(CombatType.Fast, type);
                    }
                }
                finally
                {
                    world.Map.ExecutingEventLog -= Capture;
                }
            }
        }
    }

    // Never offers nothing. Between Humans offers a battle only when both sides are human.
    // Always offers a battle when either side is human. Two computer sides are never offered.
    private static bool Offered(TacticalCombatAvailability availability, PlayerType attacker, PlayerType defender)
    {
        bool humanAttacker = attacker == PlayerType.Human;
        bool humanDefender = defender == PlayerType.Human;
        return availability switch
        {
            TacticalCombatAvailability.Never => false,
            TacticalCombatAvailability.BetweenHumans => humanAttacker && humanDefender,
            TacticalCombatAvailability.Always => humanAttacker || humanDefender,
            _ => false,
        };
    }
}
