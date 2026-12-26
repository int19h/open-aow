namespace Aow.Game.Tests;

/// <summary>
/// Issue 714. One exit decision covers the question and the write. Only a campaign save is a
/// direct target. A definition asks for a name, and nothing is written over it or beside it first.
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class Issue714ExitSaveTests
{
    [Fact]
    public void CampaignExitSaveAsksBeforeWritingADefinition()
    {
        using ExitWindowRun run = ExitWindowRun.Open();
        run.Map.FileName = "played.oasg";
        run.UseCampaign("story.cam");

        run.AskToExit();

        Assert.Contains("Do you want to save this game?", run.Prompt, comparisonType: StringComparison.Ordinal);
        Assert.DoesNotContain("story", run.Prompt, comparisonType: StringComparison.OrdinalIgnoreCase);
        run.Yes();
        run.NextFrames(2);
        Assert.True(run.SaveWindowVisible, userMessage: "the exit treated the campaign definition as a direct save");
        Assert.False(run.Wrote("story.ocam"));
        Assert.False(run.Wrote("story.cam"));
        Assert.False(run.Map.ExitPending);
    }

    [Fact]
    public void CampaignExitSaveUsesTheNameFromTheSaveWindow()
    {
        using ExitWindowRun run = ExitWindowRun.OpenPlayable();
        run.Map.FileName = "scenario.csm";
        run.UseCampaign("");

        run.AskToExit();
        run.Yes();
        run.NextFrames(2);
        Assert.True(run.SaveWindowVisible, userMessage: "the unnamed campaign exit did not open the save window");
        // Nobody is seated, so the present in-dialog save returns before it queues a token.
        // The callback then sees an empty name and leaves the game open.
        run.Map.SetSeatedPlayer(null);

        run.SaveAs("kept");

        Assert.True(run.Map.ExitPending, userMessage: "confirming the campaign save window left the game open");
        Assert.True(run.Wrote("kept.oacg"), userMessage: string.Join(separator: " | ", values: run.Warnings));
    }

    [Fact]
    public void CampaignExitSaveWritesTheSiblingOfAnOriginalSave()
    {
        using ExitWindowRun run = ExitWindowRun.OpenPlayable();
        run.Map.FileName = "scenario.csm";
        run.UseCampaign("named-campaign.acg");
        string originalPath = RtlHost.Files.HostPath("named-campaign.acg");
        byte[] originalBytes = [1, 2, 3, 4];
        File.WriteAllBytes(originalPath, bytes: originalBytes);

        run.AskToExit();
        run.Yes();
        run.NextFrames(2);

        Assert.False(run.SaveWindowVisible, userMessage: "the named campaign save opened a second file dialog");
        Assert.True(run.Map.ExitPending);
        Assert.Equal(originalBytes, File.ReadAllBytes(originalPath));
        Assert.True(File.Exists(RtlHost.Files.HostPath("named-campaign.oacg")));
    }
}
