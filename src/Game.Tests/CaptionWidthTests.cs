using System.Globalization;
using Aow.Game.Draw.Images;
using Aow.Game.Text;
using Aow.Game.UI.Controls;
using Aow.ModTool.Texts;
using Aow.Platform;
using Aow.Rtl.Localize;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 536. A caption of the port that is wider than its place, and wider than the free room beside it, fails.
/// Official captions stay as they are. This test does not record them.
/// </summary>
public sealed class CaptionWidthTests
{
    private static readonly (int Width, int Height)[] s_sizes = [(640, 480), (720, 360), (1_280, 960)];

    private static readonly (string Tag, GameSettings.Language Language)[] s_languages =
    [
        ("de", GameSettings.Language.German),
        ("fr", GameSettings.Language.French),
        ("it", GameSettings.Language.Italian),
        ("es", GameSettings.Language.Spanish),
    ];

    [InstalledFact]
    public void PortCaptionsFitThePlaceOrTheRoomBesideIt()
    {
        List<string> overflows = [];
        int portCount = 0;
        foreach ((string tag, GameSettings.Language language) in s_languages)
        {
            Words words = Words.Read(tag);
            WindowLayoutCheck.Boot(640, 480, language: language, body: (form, _) =>
            {
                foreach ((int width, int height) in s_sizes)
                {
                    WindowLayoutCheck.Resize(form, width, height);
                    portCount += Measure(form, tag: tag, size: $"{width}x{height}", words: words, overflows: overflows);
                }
            });
        }

        Assert.True(portCount > 0, userMessage: $"{portCount} captions of the port");
        Assert.True(overflows.Count == 0, userMessage: string.Join('\n', values: overflows));
    }

    private static int Measure(MainForm form, string tag, string size, Words words, List<string> overflows)
    {
        List<Caption> captions = [];
        foreach (DataModule module in form.UI.Modules)
        {
            string window = NameTable.Delphi(module.GetType());
            foreach (Component component in Descendants(module))
            {
                if (component is not UIComponent control || !control.Visible || control.OwnerComponent is null || control.FontOrNull is not { } font)
                {
                    continue;
                }

                switch (control)
                {
                    case BaseButton button when button.Text.Length > 0 && button.WinWidth > 0:
                        captions.Add(Caption.OfButton(window, control: button, font: font, text: button.Text));
                        break;
                    case Label label when label.Text.Length > 0:
                        captions.Add(Caption.OfLabel(window, label: label, font: font, text: label.Text));
                        break;
                    case TabPanel tabs when tabs.Items.Count > 0 && tabs.WinWidth > 0:
                        for (int index = 0; index < tabs.Items.Count; index++)
                        {
                            string text = tabs.Items[index];
                            if (text.Length > 0)
                            {
                                captions.Add(Caption.OfTab(window, tabs: tabs, index: index, font: font, text: text));
                            }
                        }

                        break;
                    default:
                        break;
                }
            }
        }

        int portCount = 0;
        for (int index = 0; index < captions.Count; index++)
        {
            Caption caption = captions[index];
            string whose = words.Whose(place: $"{GameTexts.Screens}/{caption.Window}/{caption.ControlName}", text: caption.Text);
            if (whose != "port")
            {
                continue;
            }

            portCount++;
            string place = caption.Place(size, others: captions, self: index);
            if (place.Contains("overflows", comparisonType: StringComparison.Ordinal))
            {
                overflows.Add($"{caption.Window} {caption.Control} {tag} {caption.TextWidth.ToString(CultureInfo.InvariantCulture)}px in {place}: {caption.Text}");
            }
        }

        return portCount;
    }

    private static IEnumerable<Component> Descendants(Component component)
    {
        yield return component;
        for (int index = 0; index < component.ComponentCount; index++)
        {
            foreach (Component child in Descendants(component.Components[index]))
            {
                yield return child;
            }
        }
    }

    private readonly record struct Box(int Left, int Top, int Right, int Bottom)
    {
        public int Width => Right - Left;

        public bool Contains(Box inner) => inner.Left >= Left && inner.Top >= Top && inner.Right <= Right && inner.Bottom <= Bottom;

        public bool Hits(Box other) => Left < other.Right && Right > other.Left && Top < other.Bottom && Bottom > other.Top;

        public static Box Of(UIComponent control) => new(control.AbsoluteLeft, control.AbsoluteTop, control.AbsoluteLeft + control.WinWidth, control.AbsoluteTop + control.WinHeight);
    }

    private readonly record struct Caption(string Window, string Control, string ControlName, string Text, int TextWidth, Box Own, Box TextBox, UIComponent Parent)
    {
        public static Caption OfButton(string window, BaseButton control, ImageLibraryFont font, string text)
        {
            int textWidth = font.GetTextWidth(text);
            Box own = Box.Of(control);
            int textLeft = own.Left + (own.Width / 2) - (textWidth / 2);
            return new(window, Control: control.Name, ControlName: control.Name, Text: text, TextWidth: textWidth, Own: own, TextBox: new Box(textLeft, Top: own.Top, Right: textLeft + textWidth, Bottom: own.Bottom), Parent: control.OwnerComponent!);
        }

        public static Caption OfLabel(string window, Label label, ImageLibraryFont font, string text)
        {
            int textWidth = font.GetTextWidth(text);
            Box own = Box.Of(label);
            int limit = label.OwnerComponent is UIComponent parent ? parent.AbsoluteLeft + parent.WinWidth : own.Left + textWidth;
            foreach (UIComponent sibling in Siblings(label))
            {
                Box box = Box.Of(sibling);
                if (box.Left > own.Left && box.Hits(new Box(own.Left, Top: own.Top, Right: limit, Bottom: own.Bottom)))
                {
                    limit = Math.Min(limit, val2: box.Left);
                }
            }

            int available = Math.Max(0, val2: limit - own.Left);
            Box place = new(own.Left, Top: own.Top, Right: own.Left + available, Bottom: own.Bottom);
            Box textBox = new(own.Left, Top: own.Top, Right: own.Left + textWidth, Bottom: own.Bottom);
            return new(window, Control: label.Name, ControlName: label.Name, Text: text, TextWidth: textWidth, Own: place, TextBox: textBox, Parent: label.OwnerComponent!);
        }

        public static Caption OfTab(string window, TabPanel tabs, int index, ImageLibraryFont font, string text)
        {
            int textWidth = font.GetTextWidth(text);
            int count = tabs.Items.Count;
            int left = tabs.AbsoluteLeft + (tabs.WinWidth * index / count);
            int width = tabs.WinWidth / count;
            Box own = new(left, Top: tabs.AbsoluteTop, Right: left + width, Bottom: tabs.AbsoluteTop + tabs.WinHeight);
            int textLeft = tabs.AbsoluteLeft + (tabs.WinWidth * ((2 * index) + 1) / (2 * count)) - (textWidth / 2);
            return new(window, Control: $"{tabs.Name} {index + 1}", ControlName: tabs.Name, Text: text, TextWidth: textWidth, Own: own, TextBox: new Box(textLeft, Top: own.Top, Right: textLeft + textWidth, Bottom: own.Bottom), Parent: tabs.OwnerComponent!);
        }

        public string Place(string size, IReadOnlyList<Caption> others, int self)
        {
            if (Own.Contains(TextBox))
            {
                return $"{size} {Own.Width}";
            }

            Box parentBox = Box.Of(Parent);
            int gapLeft = Math.Max(0, val2: Own.Left - parentBox.Left);
            int gapRight = Math.Max(0, val2: parentBox.Right - Own.Right);
            foreach (UIComponent sibling in Parent.Children)
            {
                if (!sibling.Visible || sibling.WinWidth <= 0 || sibling.WinHeight <= 0)
                {
                    continue;
                }

                Box box = Box.Of(sibling);
                if (box.Contains(Own) || !box.Hits(new Box(parentBox.Left, Top: Own.Top, Right: parentBox.Right, Bottom: Own.Bottom)))
                {
                    continue;
                }

                if (box.Right <= Own.Left)
                {
                    gapLeft = Math.Min(gapLeft, val2: Own.Left - box.Right);
                }

                if (box.Left >= Own.Right)
                {
                    gapRight = Math.Min(gapRight, val2: box.Left - Own.Right);
                }
            }

            int pastLeft = Math.Max(0, val2: Own.Left - TextBox.Left);
            int pastRight = Math.Max(0, val2: TextBox.Right - Own.Right);
            bool hitsText = false;
            for (int index = 0; index < others.Count; index++)
            {
                Caption other = others[index];
                if (index != self && other.Parent == Parent && other.TextBox.Hits(TextBox) && !other.Own.Contains(Own))
                {
                    hitsText = true;
                    break;
                }
            }

            return pastLeft <= gapLeft && pastRight <= gapRight && TextBox.Left >= parentBox.Left && TextBox.Right <= parentBox.Right && !hitsText
                ? $"{size} {Own.Width} free beside left {gapLeft} right {gapRight}"
                : $"{size} {Own.Width} overflows";
        }

        private static IEnumerable<UIComponent> Siblings(UIComponent control)
            => control.OwnerComponent is UIComponent parent
                ? parent.Children.Where(sibling => sibling != control && sibling.Visible && sibling.WinWidth > 0 && sibling.WinHeight > 0)
                : [];
    }

    private sealed class Words
    {
        private readonly HashSet<string> _official;
        private readonly HashSet<string> _own;
        private readonly Dictionary<string, string> _places;

        private Words(HashSet<string> official, HashSet<string> own, Dictionary<string, string> places)
        {
            _official = official;
            _own = own;
            _places = places;
        }

        public static Words Read(string tag)
        {
            int column = tag switch
            {
                "de" => 1,
                "fr" => 2,
                "it" => 3,
                "es" => 4,
                _ => 0,
            };
            HashSet<string> official = [];
            foreach (IReadOnlyList<MldEntry> rows in InstalledGame.Dictionaries(InstalledSave.Root).Values)
            {
                foreach (MldEntry row in rows)
                {
                    if (column < row.Translations.Count && row.Translations[column] is { Length: > 0 } translation)
                    {
                        _ = official.Add(translation);
                    }
                }
            }

            HashSet<string> own = [];
            Dictionary<string, string> places = [];
            foreach (TextEntry entry in EmbeddedTexts.Entries(tag))
            {
                if (entry.Plural is not null || !entry.IsUsed || entry.Translation.Length == 0)
                {
                    continue;
                }

                foreach (string reference in entry.References)
                {
                    if (reference.StartsWith($"{GameTexts.Screens}/", comparisonType: StringComparison.Ordinal))
                    {
                        places[reference] = entry.Translation;
                    }
                    else
                    {
                        _ = own.Add(entry.Translation);
                    }
                }
            }

            return new(official, own: own, places: places);
        }

        public string Whose(string place, string text)
            => (_places.TryGetValue(place, out string? translated) && translated == text) || (_own.Contains(text) && !_official.Contains(text))
                ? "port"
                : "original";
    }
}
