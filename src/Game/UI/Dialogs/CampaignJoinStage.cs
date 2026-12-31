namespace Aow.Game.UI.Dialogs;

/// <summary>
/// The screen of the campaign join dialog. Introduction scrolls the campaign text.
/// LeaderChoice offers the default leader. Customize opens the custom leader.
/// </summary>
public enum CampaignJoinStage : byte
{
    Introduction = 0,
    LeaderChoice = 1,
    Customize = 2,
}
