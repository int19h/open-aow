using System.Collections.Immutable;

namespace Aow.Game.UI.Commands;

/// <summary>What one row of a menu shows at one moment.</summary>
public readonly record struct MenuRow(string Text, bool IsPossible, bool IsChecked, CommandShortcut? Shortcut);

/// <summary>A row with the command that a pick runs.</summary>
public sealed class MenuItem(GameCommand command)
{
    public GameCommand Command { get; } = command;

    public MenuRow Row { get; } = new(command.Text, IsPossible: command.IsPossible, IsChecked: command.IsChecked, Shortcut: command.Shortcut);
}

/// <summary>What one menu shows at one moment.</summary>
public sealed class MenuView(MenuPlace place, string title, ImmutableArray<MenuItem> items)
{
    public MenuPlace Place { get; } = place;

    public string Title { get; } = title;

    public ImmutableArray<MenuItem> Items { get; } = items;

    public bool LooksLike(MenuView other)
        => Place == other.Place && Title == other.Title && Items.Select(item => item.Row).SequenceEqual(other.Items.Select(item => item.Row));
}
