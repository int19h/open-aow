using Aow.Game.Events;
using Aow.Game.Session;
using Aow.Game.World.Map;

namespace Aow.Game.Tests;

/// <summary>
/// The first turn of a play-by-email game has a map file and no save file yet. The end of the turn and the
/// exit then ask for the name of the save, and the dialog proposes the name of the e-mail game. A save that the player
/// opened outside of the game's folder is the same case (issue 819), because the game does not write there by itself.
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class PbemSaveDialogTests
{
    [Theory]
    [InlineData(true, "Autumn", "Autumn.asg")]
    [InlineData(true, "", "")]
    [InlineData(false, "Autumn", "Autumn.asg")]
    [InlineData(false, "", "")]
    public void AGameWithoutASaveFileAsksForItsName(bool endsTurn, string gameName, string proposedName)
        => AsksForAName("Valley.hsm", endsTurn, gameName, proposedName);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ASaveOutsideOfTheGameFolderAsksForItsName(bool endsTurn)
    {
        IFileSystem previous = RtlHost.Files;
        try
        {
            RtlHost.Files = new OutsideFiles(previous);
            AsksForAName("Valley.oasg", endsTurn, gameName: "Autumn", proposedName: "Autumn.asg");
        }
        finally
        {
            RtlHost.Files = previous;
        }
    }

    private sealed class OutsideFiles(IFileSystem inner) : DelegatingFileSystem(inner)
    {
        public override bool IsExternalPath(string path) => true;
    }

    private static void AsksForAName(string fileName, bool endsTurn, string gameName, string proposedName)
    {
        using StrategicMap map = new(null, holder: EngineFixture.Engine) { FileName = fileName };
        using IDisposable scope = EngineFixture.UseMap(map);
        Player player = map.Players[PlayerId.Player1];
        player.Status = PlayerStatus.Playing;
        player.PlayerType = PlayerType.Human;
        player.PbemSettings.Status = PbemPlayerStatuses.Playing;
        player.PbemSettings.EmailGame.Name = gameName;
        map.CurrentPlayer = PlayerId.Player1;
        List<SaveGameEventLog> asked = [];
        map.ExecutingEventLog += (_, e) => asked.Add(Assert.IsType<SaveGameEventLog>(e.Info.Log));
        PbemPlayerControl control = new(null) { Holder = EngineFixture.Engine };

        if (endsTurn)
        {
            control.EndTurn(PlayerId.Player1);
        }
        else
        {
            control.ExitGame(ExitGameMode.Exit, done: null);
        }

        SaveGameEventLog log = Assert.Single(asked);
        Assert.Equal(proposedName, log.DefaultName);
        Assert.EndsWith("EmailIn\\", log.Directory, comparisonType: StringComparison.Ordinal);
    }
}
