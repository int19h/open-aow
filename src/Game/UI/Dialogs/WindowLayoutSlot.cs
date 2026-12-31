namespace Aow.Game.UI.Dialogs;

/// <summary>
/// The stored place of a window. The registry key is this number, so the values stay.
/// AoWWinMan.pas:617 reads them and AoWWinMan.pas:831 writes them.
/// </summary>
internal enum WindowLayoutSlot
{
    PlayerInfo = 0,
    Control = 1,
    Unit = 2,

    // AoWWinMan.pas:667 reads this slot and the next, then reads the realm over both.
    // SaveLayout never writes them.
    Unapplied = 3,
    UnappliedNext = 4,
    Realm = 5,
    Scanner = 6,
    Info = 7,
    Chat = 8,
    WorldMap = 9,
    CombatUnit = 10,
    BattleMap = 11,
    CombatScanner = 12,
    Magic = 13,
}
