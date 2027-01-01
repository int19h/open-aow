using Aow.Game.Draw.Images;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Platform;
using Aow.Rtl;
using Aow.Rtl.Localize;

namespace Aow.ModTool.Texts;

/// <summary>A text of a form as the game shows it, and the room that its control has for it.</summary>
/// <param name="Place">The place of the control as the language files name it.</param>
/// <param name="Line">The number of the line in a control with several lines, such as a menu.</param>
/// <param name="Needed">The width of the text in pixels, or the number of its rows.</param>
/// <param name="Room">The pixels or the rows that the control has.</param>
/// <param name="Unit">What <paramref name="Needed"/> and <paramref name="Room"/> count.</param>
/// <param name="Font">The name of the font.</param>
/// <param name="MissingCharacters">The characters of the text that the font does not have.</param>
internal readonly record struct ShownText(string Place, int Line, string Text, int Needed, int Room, string Unit, string Font, string MissingCharacters)
{
    private const string Pixels = "pixels";
    private const string Rows = "rows";

    public bool IsTooLong => Needed > Room;

    /// <summary>
    /// The texts of every form at its first size. A text that the game fills in later, such as a message, has no room yet and
    /// is not here.
    /// </summary>
    public static IReadOnlyList<ShownText> Of(MainForm form)
    {
        List<ShownText> texts = [];
        foreach (DataModule module in form.UI.Modules)
        {
            string formName = NameTable.Delphi(module.GetType());
            foreach (Component component in Descendants(module))
            {
                texts.AddRange(Of(component, place: new TextPlace(GameTexts.Screens, Form: formName, Component: component == module ? "" : component.Name)));
            }
        }

        return texts;
    }

    private static IEnumerable<ShownText> Of(Component component, TextPlace place)
    {
        return component switch
        {
            Menu { ImageLibraryFrame: not null, FontOrNull: { } font } menu => Lines(menu.Items, font, room: RoomOf(menu)),
            Memo { FontOrNull: { } font, Items.Count: > 0 } memo => OfMemo(memo, font),
            TabPanel { FontOrNull: { } font, Items.Count: > 0 } tabs => Lines(tabs.Items, font, room: tabs.WinWidth / tabs.Items.Count),
            ListBox { FontOrNull: { } font, VerticalScrollBar: null } list => Lines(list.Items, font, room: list.WinWidth),
            BaseButton { FontOrNull: { } font } button => Lines([button.Text], font, room: button.WinWidth),
            Label { FontOrNull: { } font, WindowOrNull: { } window } label => Lines([label.Text], font, room: window.WinWidth - label.WinLeft),
            _ => [],
        };

        IEnumerable<ShownText> Lines(IEnumerable<string> lines, ImageLibraryFont font, int room)
            => lines.Select((text, index) => new ShownText(place.Reference, Line: index + 1, text, Needed: font.GetTextWidth(text), Room: room, Unit: Pixels, Font: font.Name,
                MissingCharacters: string.Concat(font.CharactersWithoutGlyph(text)))).Where(text => text.Text.Length != 0);

        // A memo breaks its text into rows. One with a scroll bar shows all of them.
        IEnumerable<ShownText> OfMemo(Memo memo, ImageLibraryFont font)
        {
            memo.Validate();
            if (!memo.Valid)
            {
                return [];
            }

            memo.SetSize();
            string text = string.Join(separator: '\n', values: memo.Items);
            int rowsCount = memo.Lines.Count;
            while (rowsCount > 0 && string.IsNullOrWhiteSpace(memo.Lines[rowsCount - 1]))
            {
                rowsCount--;
            }

            return rowsCount == 0 ? [] : [new(place.Reference, Line: 1, text, Needed: memo.VerticalScrollBar is null ? rowsCount : 0, Room: memo.CountVisibleRows(), Unit: Rows, Font: font.Name,
                MissingCharacters: string.Concat(font.CharactersWithoutGlyph(text)))];
        }
    }

    // The frame stands beside the lines of a menu. A start menu has a narrower one.
    private static int RoomOf(Menu menu)
        => menu.WinWidth - menu.BorderWidth - ImageDraw.Required(menu.ImageLibraryFrame, index: menu.ImageLibraryIndexFrame + 3).Width
            - ImageDraw.Required(menu.ImageLibraryFrame, index: menu.ImageLibraryIndexFrame + (menu is StartMenu ? 2 : 4)).Width;

    private static IEnumerable<Component> Descendants(Component component)
    {
        yield return component;
        for (int i = 0; i < component.ComponentCount; i++)
        {
            foreach (Component child in Descendants(component.Components[i]))
            {
                yield return child;
            }
        }
    }
}
