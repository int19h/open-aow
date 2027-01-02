using Aow.Game.Host;
using Aow.Game.Session;
using Aow.Game.World.Map;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 715. A load prepares one request. The save that the exit asks for edits LastFileName
/// afterwards. The next frame opens the request, and that edited name stays the last name.
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class Issue715LoadAfterSaveTests
{
    [Fact]
    public void SaveBeforeLoadOpensTheChosenScenario()
    {
        using DialogReviewFold3Tests.RunningGame game = DialogReviewFold3Tests.RunningGame.Open();
        _ = game.InstallScenario("live.oasg", day: 4);
        _ = game.WriteSave("chosen.oasg", day: 9);
        AskForAName(game, storedName: "valley.hsm");

        game.AskByLoading("chosen.oasg");

        AssertQuestionIsOpen(game, day: 4);
        game.Message.YesBtnClick();
        game.NextFrames(2);
        Assert.True(game.FileDialog.Window.Visible, userMessage: "the scenario exit did not open the save window");
        game.FileDialog.SaveFileNameEdit.Text = "other";
        game.FileDialog.OpenbutClick();
        AssertSavedThenDeferred(game, written: "other.oasg");

        game.OpenDeferredGame();

        AssertOpened(game, day: 9, campaignId: null);
    }

    [Fact]
    public void SaveBeforeLoadOpensTheChosenCampaign()
    {
        using DialogReviewFold3Tests.RunningGame game = DialogReviewFold3Tests.RunningGame.Open();
        WriteStartedCampaign(game, name: "chosen.oacg", day: 9, scenarioId: 9);
        _ = game.InstallScenario("live.oasg", day: 4);
        AskForAName(game, storedName: "valley.hsm");

        game.AskByLoading("chosen.oacg");

        AssertQuestionIsOpen(game, day: 4);
        game.Message.YesBtnClick();
        game.NextFrames(2);
        Assert.True(game.FileDialog.Window.Visible, userMessage: "the scenario exit did not open the save window");
        game.FileDialog.SaveFileNameEdit.Text = "other";
        game.FileDialog.OpenbutClick();
        AssertSavedThenDeferred(game, written: "other.oasg");

        game.OpenDeferredGame();

        AssertOpened(game, day: 9, campaignId: 9);
    }

    [Fact]
    public void SaveBeforeLoadOpensTheChosenScenarioFromACampaign()
    {
        using DialogReviewFold3Tests.RunningGame game = DialogReviewFold3Tests.RunningGame.Open();
        _ = game.InstallScenario("live.oasg", day: 4);
        _ = game.WriteSave("chosen.oasg", day: 9);
        game.EnsureCampaignClass();
        game.Engine.NewCampaign(WorldMapCampaign.ClassId);
        WorldMapCampaign campaign = game.Engine.Campaign ?? throw new InvalidOperationException("The campaign is missing.");
        campaign.FileName = "story.cam";
        campaign.ScenarioStarted = true;
        campaign.CurrentScenarioId = 3;
        AskForAName(game, storedName: "valley.hsm");

        game.AskByLoading("chosen.oasg");

        AssertQuestionIsOpen(game, day: 4);
        game.Message.YesBtnClick();
        game.NextFrames(2);
        Assert.True(game.FileDialog.Window.Visible, userMessage: "the campaign exit did not open the save window");
        game.FileDialog.SaveFileNameEdit.Text = "other";
        game.FileDialog.OpenbutClick();
        AssertSavedThenDeferred(game, written: "other.oacg");

        game.OpenDeferredGame();

        AssertOpened(game, day: 9, campaignId: null);
    }

    [Fact]
    public void DirectSaveBeforeLoadOpensTheChosenScenario()
    {
        using DialogReviewFold3Tests.RunningGame game = DialogReviewFold3Tests.RunningGame.Open();
        string live = game.InstallScenario("live.oasg", day: 4);
        _ = game.WriteSave("chosen.oasg", day: 9);
        AskForAName(game, storedName: live);

        game.AskByLoading("chosen.oasg");

        Assert.Contains("live.oasg", game.Message.MessageMemo.Items.Text, comparisonType: StringComparison.OrdinalIgnoreCase);
        Assert.Equal(expected: 4, actual: game.Engine.StrategicMap?.Day);
        game.Message.YesBtnClick();
        game.NextFrames(2);
        Assert.False(game.FileDialog.Window.Visible, userMessage: "the named scenario save opened a file dialog");
        Assert.Equal(expected: DeferredSetupAction.OpenSelectedGame, actual: GameHost.DeferredSetupAction);
        // The name of the dialog belongs to the game that runs, so it changes with the load.
        Assert.DoesNotContain("chosen.oasg", game.FileDialog.LastFileName, comparisonType: StringComparison.OrdinalIgnoreCase);

        game.OpenDeferredGame();

        AssertOpened(game, day: 9, campaignId: null);
        Assert.Contains("chosen.oasg", game.FileDialog.LastFileName, comparisonType: StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void DeferredOpenWithoutARequestLoadsTheLastFileName()
    {
        using DialogReviewFold3Tests.RunningGame game = DialogReviewFold3Tests.RunningGame.Open();
        string path = game.WriteSave("boot.oasg", day: 9);
        game.FileDialog.FileDialogWindowCreate();
        game.FileDialog.LastFileName = path;
        GameHost.DeferredSetupAction = DeferredSetupAction.OpenSelectedGame;

        game.OpenDeferredGame();

        AssertOpened(game, day: 9, campaignId: null);
        Assert.Equal(expected: game.Engine.StrategicMap?.FileName, actual: game.FileDialog.LastFileName);
    }

    private static void WriteStartedCampaign(DialogReviewFold3Tests.RunningGame game, string name, int day, int scenarioId)
    {
        _ = game.InstallScenario("donor.oasg", day: day);
        game.EnsureCampaignClass();
        game.Engine.NewCampaign(WorldMapCampaign.ClassId);
        WorldMapCampaign campaign = game.Engine.Campaign ?? throw new InvalidOperationException("The campaign is missing.");
        campaign.ScenarioStarted = true;
        campaign.CurrentScenarioId = scenarioId;
        game.Engine.SaveCampaign(Path.Combine(game.SaveDirectory, name));
        game.Engine.CloseCampaign();
    }

    private static void AskForAName(DialogReviewFold3Tests.RunningGame game, string storedName)
    {
        StrategicMap map = game.Engine.StrategicMap ?? throw new InvalidOperationException("The running map is missing.");
        map.FileName = storedName;
        map.SetModified();
        game.ArmDialogs();
    }

    private static void AssertQuestionIsOpen(DialogReviewFold3Tests.RunningGame game, int day)
    {
        Assert.Contains("Do you want to save this game?", game.Message.MessageMemo.Items.Text, comparisonType: StringComparison.Ordinal);
        Assert.Equal(expected: day, actual: game.Engine.StrategicMap?.Day);
        Assert.False(game.Engine.StrategicMap!.ExitPending);
        Assert.False(game.FileDialog.Window.Visible);
    }

    private static void AssertSavedThenDeferred(DialogReviewFold3Tests.RunningGame game, string written)
    {
        Assert.True(File.Exists(Path.Combine(game.SaveDirectory, written)), userMessage: $"{written} was not written");
        Assert.Equal(expected: DeferredSetupAction.OpenSelectedGame, actual: GameHost.DeferredSetupAction);
        Assert.Contains("other", game.FileDialog.LastFileName, comparisonType: StringComparison.OrdinalIgnoreCase);
        Assert.Equal(expected: 4, actual: game.Engine.StrategicMap?.Day);
    }

    private static void AssertOpened(DialogReviewFold3Tests.RunningGame game, int day, int? campaignId)
    {
        int? openedId = game.Engine.Campaign?.CurrentScenarioId;
        int? openedDay = game.Engine.StrategicMap?.Day;
        Assert.True(
            openedId == campaignId && openedDay == day,
            userMessage: $"campaign={openedId} file={game.Engine.Campaign?.FileName} day={openedDay} last={game.FileDialog.LastFileName}");
    }
}
