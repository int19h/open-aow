using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;

namespace Aow.Game.UI.Commands;

/// <summary>
/// One thing that the player can ask of the game from outside of its picture (docs/specs/platform.md section 3.1). It says
/// its name in the language of the game, whether it is possible now and whether it is checked. A menu of the system shows
/// this and knows no rule of the game.
/// </summary>
public abstract class GameCommand(UIContext ui)
{
    protected UIContext UI { get; } = ui;

    public abstract string Text { get; }

    public abstract bool IsPossible { get; }

    public virtual bool IsChecked => false;

    public virtual CommandShortcut? Shortcut => null;

    /// <summary>A menu of a system that guards its clipboard gives this command the text with the pick.</summary>
    public virtual bool IsPaste => false;

    /// <summary>Does it between two updates of the game. A choice that the game passed by in the meantime does nothing.</summary>
    /// <returns>Whether it was possible.</returns>
    public bool Run()
    {
        if (!IsPossible)
        {
            return false;
        }

        // The pick of a row closes the dragon menu, so a pick from outside does too.
        foreach (Menu menu in UI.General.Manager.Children.OfType<Menu>())
        {
            menu.Visible = false;
        }

        Execute();
        return true;
    }

    protected abstract void Execute();
}
