using System.Collections.Immutable;
using Aow.Game.Magic.Spells;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;

namespace Aow.Game.UI.Dialogs;

// The spell book and the research book on a small image (issue 778): three spells to a page instead of four, and the
// bookmarks at the sides.
public sealed partial class SpellBook
{
    // The two open pages have a place for eight spells. A small image leaves the last one of each page free.
    private const int PlacesPerPage = 4;
    private const int SmallSpellsPerPage = 3;

    private const int SmallHeaderTop = 14;
    private const int SmallFirstSpellTop = 42;
    private const int SmallSpellDistance = 102;

    // The rows above the first spell on the image, the last spell and two free rows.
    private const int SmallSpellsEdge = SmallFirstSpellTop + 82 + 2;

    private int SpellsPerPage => Book.WindowManagerOrNull is { IsSmallImage: true } ? SmallSpellsPerPage : PlacesPerPage;

    // The two open pages together.
    private int ShownSpellCount => 2 * SpellsPerPage;

    // The first spell that the open pages show. The image can get another size, which gives the pages other numbers,
    // so the book keeps the spell and not the number.
    private int _firstSpell;

    public int Page
    {
        get => _firstSpell / ShownSpellCount;
        set => _firstSpell = value * ShownSpellCount;
    }

    // The spell in a place of the open pages. The small pages leave the last place of each page free.
    private Spell? PlacedSpell(int place)
    {
        (int page, int row) = Math.DivRem(place, PlacesPerPage);
        return row < SpellsPerPage ? _spells[(Page * ShownSpellCount) + (page * SpellsPerPage) + row] : null;
    }

    private void SetSmallLayout()
    {
        Book.SetBookmarks(left: [[InfoButton], [GlobalButton, UnitButton, CombatButton]], right: [[(Button)NamedControl("Cancel")]]);
        Book.SmallLayout += ArrangeSmall;
        Book.LayoutSwitched += (_, _) => RefillPages();
    }

    // A book that was not opened for a hero has no spells.
    private void RefillPages()
    {
        if (HeroOrNull is not null)
        {
            UpdateSpellPages();
        }
    }

    private void ArrangeSmall()
    {
        LeftHeaderLabel.Alignment.TopOffset = SmallHeaderTop;
        RightHeaderLabel.Alignment.TopOffset = SmallHeaderTop;
        PlaceSpells([Spell1Panel, Spell2Panel, Spell3Panel]);
        PlaceSpells([Spell5Panel, Spell6Panel, Spell7Panel]);
        PlaceCastingPoints();
    }

    private void PlaceSpells(ImmutableArray<Panel> panels)
    {
        // On a very low image the last spell of a page ends above the lower edge (issue 788).
        int distance = Math.Min(SmallSpellDistance, val2: (UI.General.Manager.WinHeight - SmallSpellsEdge) / (SmallSpellsPerPage - 1));
        for (int i = 0; i < panels.Length; i++)
        {
            panels[i].Alignment.TopOffset = SmallFirstSpellTop + (i * distance);
        }
    }

    // The place of the upper casting points on the turned bookmark of the title page. The three labels are in the
    // middle of its bright part then, as on the bookmark of the full layout.
    private const int CastingPointsLeft = 15;
    private const int CastingPointsTop = 8;

    private void PlaceCastingPoints()
    {
        int right = InfoButton.WinLeft + CastingPointsLeft - CastingPointsMaxLabel.WinLeft;
        int down = InfoButton.WinTop + CastingPointsTop - CastingPointsMaxLabel.WinTop;
        foreach (Label label in (ReadOnlySpan<Label>)[CastingPointsMaxLabel, SlashLabel, CurrentPointsLabel])
        {
            label.WinLeft += right;
            label.WinTop += down;
        }
    }
}
