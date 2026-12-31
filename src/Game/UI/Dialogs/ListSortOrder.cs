namespace Aow.Game.UI.Dialogs;

/// <summary>
/// The column sort of <see cref="General.SortLists"/>. AoWWinMan.pas:123.
/// Name order compares the text. Number order compares the parsed integers.
/// </summary>
public enum ListSortOrder : byte
{
    NameAscending = 0,
    NameDescending = 1,
    NumberDescending = 2,
    NumberAscending = 3,
}
