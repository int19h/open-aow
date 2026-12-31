using Aow.Engine.Nodes;
using Aow.Game.UI.Controls;

namespace Aow.Game.UI.Dialogs;

/// <summary>The name and cost order of an ability list. Leader setup and hero upgrade use the same four orders.</summary>
internal enum AbilityListSort : byte
{
    NameAscending = 0,
    NameDescending = 1,
    CostAscending = 2,
    CostDescending = 3,
}

/// <summary>Puts the two columns of an ability list in order.</summary>
internal static class AbilityListSorting
{
    extension(AbilityListSort sort)
    {
        /// <summary>Sorts the column that the order names. The other column follows it row by row.</summary>
        public void Apply(ListBox names, ListBox costs)
        {
            switch (sort)
            {
                case AbilityListSort.NameAscending:
                    names.Items.SortStringsAscending(linkedStrings: [costs.Items]);
                    break;
                case AbilityListSort.NameDescending:
                    names.Items.SortStringsDescending(linkedStrings: [costs.Items]);
                    break;
                case AbilityListSort.CostAscending:
                    costs.Items.SortStringsNumericalAscending(linkedStrings: [names.Items]);
                    break;
                case AbilityListSort.CostDescending:
                    costs.Items.SortStringsNumericalDescending(linkedStrings: [names.Items]);
                    break;
                default:
                    break;
            }
        }
    }
}
