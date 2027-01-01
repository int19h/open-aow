// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Game;
using Aow.Rtl;
using Aow.Rtl.Localize;
using static Aow.Rtl.DelphiStrings;

namespace Aow.Engine.Storage;

public sealed class TranslateTextStream(GameEngine engine) : TranslateVisit(engine)
{
    // The creator sets the dictionary right after construction, before the stream visits an object.
    public IvDictionary FDictionary { get; internal set; } = null!;

    // Army.PAS:5614
    public override void TranslateStrings(EngineObject holder, string member, DelphiStringCollection lines)
    {
        if (lines.Count != 0)
        {
            // The join puts <eol> between lines and not after the last, as the loop did.
            string text = string.Join(separator: "<eol>", values: lines);

            text = Translate(holder, member: member, text: text);
            lines.Clear();
            do
            {
                int endOfLine = Pos("<eol>", haystack: text);
                int lineFeed = Pos("\n", haystack: text);
                if ((endOfLine < lineFeed || lineFeed == 0) && endOfLine != 0)
                {
                    _ = lines.Add(Copy(text, index: 1, count: endOfLine - 1));
                    text = Copy(text, index: endOfLine + 5, count: text.Length - endOfLine - 4);
                }
                else
                {
                    if ((lineFeed < endOfLine || endOfLine == 0) && lineFeed != 0)
                    {
                        // Army.PAS:5638. A line feed and every carriage return directly beside it are
                        // one break. A lone carriage return stays. The read stays inside the string
                        // (deviations.md section 43).
                        LineFeedSplit.Cut cut = LineFeedSplit.BreakAt(text, lineFeed: lineFeed);
                        _ = lines.Add(Copy(text, index: 1, count: cut.LineLength));
                        text = Copy(text, index: cut.Next, count: text.Length - cut.Next + 1);
                    }
                    else
                    {
                        _ = lines.Add(text);
                        text = "";
                    }
                }
            }
            while (!IsEmpty(text));
        }
    }

    // Army.PAS:5609
    public override void TranslateString(EngineObject holder, string member, ref string value)
        => value = Translate(holder, member: member, text: value);

    // A text of the rules is found by the permanent name of its object, or else of the nearest owner that has one.
    private string Translate(EngineObject holder, string member, string text)
    {
        for (EngineObject? current = holder; current is not null; current = current.Owner)
        {
            if (current is ICatalogText { TextEntry: { } entry })
            {
                return FDictionary.TranslateEntry(text, entry: entry, member: member);
            }
        }

        return FDictionary.Translate(text);
    }
}
