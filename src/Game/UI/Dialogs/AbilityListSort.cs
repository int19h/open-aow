namespace Aow.Game.UI.Dialogs;

/// <summary>The name and cost order of an ability list. Leader setup and hero upgrade use the same four orders.</summary>
internal enum AbilityListSort : byte
{
    NameAscending = 0,
    NameDescending = 1,
    CostAscending = 2,
    CostDescending = 3,
}
