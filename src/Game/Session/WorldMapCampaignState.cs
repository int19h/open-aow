namespace Aow.Game.Session;

/// <summary>What the world map screen does with the campaign. The screen goes from one state to the next.
/// No save holds the state.</summary>
public enum WorldMapCampaignState
{
    /// <summary>The book tells how the last scenario ended.</summary>
    Outro = 0,
    ChoosePath = 1,

    /// <summary>The book tells about the chosen scenario.</summary>
    Intro = 2,

    /// <summary>The player picks the heroes, units and items that come along.</summary>
    Transfer = 3,

    /// <summary>The leader learns new spheres when the scenario has a race that the campaign has not led.</summary>
    NewSpheres = 4,
    PlayerPawnMoves = 5,
    EnemyPawnMoves = 6,
    LoadScenario = 7,
    Playing = 8,

    /// <summary>The book tells about the current scenario again.</summary>
    History = 10,
}
