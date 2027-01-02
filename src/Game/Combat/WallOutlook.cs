namespace Aow.Game.Combat;

/// <summary>What the attackers of a fast battle can do at a standing wall. Each unit counts once, for the best that it can do.</summary>
/// <param name="BreakerCount">The units that break the wall, so that all of them get in.</param>
/// <param name="CrosserCount">The units that get over the wall or through it.</param>
/// <param name="ReacherCount">The units that only hit somebody behind the wall. They do not get into an empty place.</param>
/// <param name="HeldUpCount">The units that can do nothing.</param>
public readonly record struct WallOutlook(int BreakerCount, int CrosserCount, int ReacherCount, int HeldUpCount)
{
    /// <summary>Whether there is a battle and not only the word that nobody can breach the wall.</summary>
    public bool HasBattle => BreakerCount + CrosserCount + ReacherCount != 0;
}
