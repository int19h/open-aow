using Aow.Game.Session;

namespace Aow.Game.UI.Dialogs;

// A command of the seated player. The task bar stays up while the seat is empty, so each
// handler of that player returns before it reads the seat.
internal static class SeatedCommand
{
    internal static bool Available(UIContext ui) => ui.Engine.StrategicMapOrNull?.SeatedPlayer is not null;

    // The dragon menu of the map has the save, and the menu of a battle has none. SaveGameTokenEvent writes only in the
    // turn of the seated player, so a save at another time would do nothing.
    internal static bool CanSave(UIContext ui)
        => Available(ui)
            && ui.Engine.StrategicMap is { CombatMap: null } map
            && (map.PlayMode == PlayMode.Simultaneous || map.CurrentPlayer == map.SeatedPlayer);
}
