namespace Aow.Game.UI.Commands;

/// <summary>The menu bar of a system that has one. It shows what it gets and decides nothing.</summary>
public interface IMenuBar
{
    /// <summary>Shows these menus instead of the last ones. Called on the main thread, and only when something changed.</summary>
    /// <param name="pick">Takes the command that the player picked. It works on any thread and does nothing itself.</param>
    void Show(IReadOnlyList<MenuView> menus, Action<GameCommand> pick);
}
