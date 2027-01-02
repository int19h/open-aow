using System.Collections.Concurrent;
using Aow.Game.Host;
using Aow.Game.Text;
using Aow.Game.UI.Dialogs;
using Aow.Rtl.Localize;

namespace Aow.Game.UI.Commands;

/// <summary>
/// The commands of the game for a menu of the system (docs/specs/platform.md section 3.1). The host calls
/// <see cref="RunFrame"/> between two updates of the game. What the player picked runs there, and the menu follows the game.
/// </summary>
public sealed class GameCommands
{
    // The dragon menu has the first two. The others are behind the help buttons of the panels.
    private static readonly int[] s_helpIds = [507, 500, 501, 502, 503, 504, 505, 506];

    private readonly ConcurrentQueue<Action> _posted = [];
    private readonly UIContext _ui;
    private readonly IMenuBar _menuBar;
    private readonly OpenCommand _open;
    private readonly SaveCommand _save;
    private readonly PasteCommand _paste;
    private readonly FullScreenCommand _fullScreen;
    private readonly HelpCommand[] _help;
    private IReadOnlyList<MenuView> _shown = [];

    public GameCommands(UIContext ui, IMenuBar menuBar, ISaveFileDialogs dialogs)
    {
        _ui = ui;
        _menuBar = menuBar;
        OneFileDialog dialog = new(dialogs, post: _posted.Enqueue);
        _open = new(ui, dialog);
        _save = new(ui, dialog);
        _paste = new(ui);
        _fullScreen = new(ui);
        _help = [.. s_helpIds.Select(helpId => new HelpCommand(ui, helpId))];
    }

    /// <summary>Opens a save of the host, such as one that the player clicked in the file manager of the system. Any thread can call it.</summary>
    public void Open(string path) => _posted.Enqueue(() => _open.Open(path));

    /// <summary>Runs what the player picked since the last frame, and shows the commands as they are now.</summary>
    /// <param name="call">Runs one of them. The host reports an error of the command and goes on.</param>
    public void RunFrame(Action<Action> call)
    {
        // A command that answers at once waits for the next frame.
        for (int count = _posted.Count; count > 0 && _posted.TryDequeue(out Action? action); count--)
        {
            call(action);
        }

        call(_open.OpenWaitingFile);
        IReadOnlyList<MenuView> menus = Menus();
        if (menus.Count != _shown.Count || !menus.Zip(_shown).All(pair => pair.First.LooksLike(pair.Second)))
        {
            _shown = menus;
            _menuBar.Show(menus, pick: command => _posted.Enqueue(() => command.Run()));
        }
    }

    /// <summary>The menus as they are now.</summary>
    public IReadOnlyList<MenuView> Menus()
    {
        return
        [
            View(MenuPlace.File, title: PortMessage.Translate(PortText.MenuFile), commands: [_open, _save]),
            View(MenuPlace.Edit, title: PortMessage.Translate(PortText.MenuEdit), commands: [_paste]),
            View(MenuPlace.View, title: PortMessage.Translate(PortText.MenuView), commands: ViewCommands()),
            View(MenuPlace.Help, title: _ui.HelpWindow.Caption, commands: _help),
        ];
    }

    private static MenuView View(MenuPlace place, string title, IEnumerable<GameCommand> commands)
        => new(place, title: title, items: [.. commands.Select(command => new MenuItem(command))]);

    private IEnumerable<GameCommand> ViewCommands()
    {
        if (GameHost.MainFormOrNull?.Display.Host is not { } host)
        {
            return [];
        }

        IEnumerable<GameCommand> scales = VideoDialog.Choices(host, isFullscreen: host.FullscreenForDialog).Select(choice => new ScaleCommand(_ui, choice));
        return host.FullscreenCapability == FullscreenCapability.Changeable ? scales.Append(_fullScreen) : scales;
    }
}
