using Aow.Game.Magic.Spells;
using Aow.Rtl.Host;

namespace Aow.Game.UI.Dialogs;

/// <summary>
/// The spell book's memory of the page each player last opened, by the first spell on it, because a
/// small image has fewer spells on a page. <see cref="Remember"/> writes one player's slot.
/// <see cref="Recall"/> of a player who has no stored page returns the first Global page.
/// Under <see cref="GateSwitches.EmulateOriginalBugs"/> a remember of a lower player drops every
/// higher player's page, as the original list count did.
/// </summary>
public sealed class PlayerSpellPages
{
    private readonly List<PlayerSpellPage> _pages = [];

    public readonly record struct PlayerSpellPage(SpellType SpellType, int FirstSpell);

    public void Remember(int playerIndex, SpellType spellType, int firstSpell)
    {
        if (GateSwitches.EmulateOriginalBugs && _pages.Count > playerIndex + 1)
        {
            _pages.RemoveRange(playerIndex + 1, count: _pages.Count - (playerIndex + 1));
        }

        PlayerSpellPage stored = new(spellType, firstSpell);
        while (_pages.Count <= playerIndex)
        {
            _pages.Add(new PlayerSpellPage(SpellType.Global, FirstSpell: 0));
        }

        _pages[playerIndex] = stored;
    }

    public PlayerSpellPage Recall(int playerIndex)
        => (uint)playerIndex < (uint)_pages.Count
            ? _pages[playerIndex]
            : new PlayerSpellPage(SpellType.Global, FirstSpell: 0);

    public void Clear() => _pages.Clear();
}
