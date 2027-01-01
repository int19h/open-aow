using System.Collections.Frozen;
using System.Globalization;

namespace Aow.Rtl.Localize;

/// <summary>
/// Which form of a text a language has for a number. It is the line <c>Plural-Forms</c> of a PO file, and a file without a
/// usable line takes the rule of its language (docs/specs/texts.md section 2).
/// </summary>
public sealed class PluralRule
{
    // No language has more than six forms.
    private const int MaximumFormsCount = 10;

    // A rule is one short line. The limit also keeps the depth of the parentheses small.
    private const int MaximumLength = 300;

    // A rule repeats itself after 100 numbers, and the zeros of a million matter to some languages.
    private const int CheckedCount = 1_000;
    private static readonly long[] s_checkedLargeNumbers = [1_000_000, 1_000_001, 2_000_000, int.MaxValue];

    private const string OneAndManyForms = "nplurals=2; plural=(n != 1);";
    private const string UpToOneForms = "nplurals=2; plural=(n > 1);";
    private const string SingleForm = "nplurals=1; plural=0;";
    private const string EastSlavicForms = "nplurals=3; plural=(n%10==1 && n%100!=11 ? 0 : n%10>=2 && n%10<=4 && (n%100<12 || n%100>14) ? 1 : 2);";
    private const string CzechForms = "nplurals=3; plural=(n==1 ? 0 : n>=2 && n<=4 ? 1 : 2);";

    private static readonly FrozenDictionary<string, string> s_languages = new Dictionary<string, string>
    {
        ["af"] = OneAndManyForms,
        ["be"] = EastSlavicForms,
        ["bg"] = OneAndManyForms,
        ["br"] = UpToOneForms,
        ["bs"] = EastSlavicForms,
        ["ca"] = OneAndManyForms,
        ["co"] = OneAndManyForms,
        ["cs"] = CzechForms,
        ["cy"] = "nplurals=4; plural=(n==1 ? 0 : n==2 ? 1 : n!=8 && n!=11 ? 2 : 3);",
        ["da"] = OneAndManyForms,
        ["de"] = OneAndManyForms,
        ["el"] = OneAndManyForms,
        ["en"] = OneAndManyForms,
        ["eo"] = OneAndManyForms,
        ["es"] = OneAndManyForms,
        ["et"] = OneAndManyForms,
        ["eu"] = OneAndManyForms,
        ["fi"] = OneAndManyForms,
        ["fo"] = OneAndManyForms,
        ["fr"] = UpToOneForms,
        ["fy"] = OneAndManyForms,
        ["ga"] = "nplurals=5; plural=(n==1 ? 0 : n==2 ? 1 : n>2 && n<7 ? 2 : n>6 && n<11 ? 3 : 4);",
        ["gd"] = "nplurals=4; plural=(n==1 || n==11 ? 0 : n==2 || n==12 ? 1 : n>2 && n<20 ? 2 : 3);",
        ["gl"] = OneAndManyForms,
        ["hr"] = EastSlavicForms,
        ["hu"] = OneAndManyForms,
        ["ia"] = OneAndManyForms,
        ["id"] = SingleForm,
        ["is"] = "nplurals=2; plural=(n%10!=1 || n%100==11);",
        ["it"] = OneAndManyForms,
        ["ja"] = SingleForm,
        ["jbo"] = SingleForm,
        ["ko"] = SingleForm,
        ["lb"] = OneAndManyForms,
        ["lt"] = "nplurals=3; plural=(n%10==1 && n%100!=11 ? 0 : n%10>=2 && (n%100<10 || n%100>=20) ? 1 : 2);",
        ["lv"] = "nplurals=3; plural=(n%10==1 && n%100!=11 ? 0 : n!=0 ? 1 : 2);",
        ["ms"] = SingleForm,
        ["nb"] = OneAndManyForms,
        ["nl"] = OneAndManyForms,
        ["nn"] = OneAndManyForms,
        ["no"] = OneAndManyForms,
        ["oc"] = UpToOneForms,
        ["pl"] = "nplurals=3; plural=(n==1 ? 0 : n%10>=2 && n%10<=4 && (n%100<12 || n%100>14) ? 1 : 2);",
        ["pt"] = OneAndManyForms,
        ["pt-BR"] = UpToOneForms,
        ["rm"] = OneAndManyForms,
        ["ro"] = "nplurals=3; plural=(n==1 ? 0 : n==0 || (n%100>0 && n%100<20) ? 1 : 2);",
        ["ru"] = EastSlavicForms,
        ["sk"] = CzechForms,
        ["sl"] = "nplurals=4; plural=(n%100==1 ? 0 : n%100==2 ? 1 : n%100==3 || n%100==4 ? 2 : 3);",
        ["sq"] = OneAndManyForms,
        ["sr"] = EastSlavicForms,
        ["sv"] = OneAndManyForms,
        ["sw"] = OneAndManyForms,
        ["th"] = SingleForm,
        ["tr"] = UpToOneForms,
        ["uk"] = EastSlavicForms,
        ["vi"] = SingleForm,
        ["zh"] = SingleForm,
    }.ToFrozenDictionary(LocalizationLanguage.TagComparer);

    private readonly Func<long, long> _form;

    private PluralRule(string text, int formsCount, Func<long, long> form)
    {
        Text = text;
        FormsCount = formsCount;
        _form = form;
    }

    /// <summary>One form for 1 and one for every other number, as in English.</summary>
    public static PluralRule OneAndMany { get; } = Read(OneAndManyForms)!;

    /// <summary>The line of the header behind its name.</summary>
    public string Text { get; }

    public int FormsCount { get; }

    /// <summary>The rule that the game knows for a language, or null. A variant without a rule of its own has the one of its language.</summary>
    public static PluralRule? Of(string tag)
        => s_languages.TryGetValue(tag.Replace('_', newChar: '-'), out string? text) || s_languages.TryGetValue(tag.Split('-', '_')[0], out text) ? Read(text) : null;

    /// <summary>Reads the line of a header. A line with a mistake, or with a form that the language does not have, gives null.</summary>
    public static PluralRule? Read(string? text)
    {
        if (text is null || text.Length > MaximumLength)
        {
            return null;
        }

        int formsCount = 0;
        Func<long, long>? form = null;
        foreach (string part in text.Split(';', options: StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            string[] sides = part.Split('=', count: 2, options: StringSplitOptions.TrimEntries);
            string value = sides[^1];
            switch (sides[0])
            {
                case "nplurals":
                    if (!int.TryParse(value, style: NumberStyles.None, provider: CultureInfo.InvariantCulture, result: out formsCount))
                    {
                        return null;
                    }

                    break;
                case "plural":
                    form = new Parser(value).Read();
                    break;
                default:
                    return null;
            }
        }

        if (form is null || formsCount is < 1 or > MaximumFormsCount)
        {
            return null;
        }

        PluralRule rule = new(text, formsCount, form);
        return Enumerable.Range(0, count: CheckedCount).Select(static number => (long)number).Concat(s_checkedLargeNumbers).All(number => rule.Find(number) >= 0) ? rule : null;
    }

    /// <summary>The number of the form for a count. A count that the game does not know takes the last form, which is the one for many.</summary>
    public int FormOf(long? count) => count is { } number && Find(number) is >= 0 and int form ? form : FormsCount - 1;

    public override bool Equals(object? obj) => obj is PluralRule rule && rule.Text == Text;

    public override int GetHashCode() => FormsCount;

    private int Find(long number)
    {
        try
        {
            return _form(number) is >= 0 and long form && form < FormsCount ? (int)form : -1;
        }
        catch (ArithmeticException)
        {
            return -1;
        }
    }

    /// <summary>The part of C that a rule is written in: numbers, n, and the operators for numbers and conditions.</summary>
    private sealed class Parser(string text)
    {
        private static readonly string[][] s_levels = [["||"], ["&&"], ["==", "!="], ["<=", ">=", "<", ">"], ["+", "-"], ["*", "/", "%"]];

        private int _position;
        private bool _isBroken;

        public Func<long, long>? Read()
        {
            Func<long, long> result = Choice();
            return _isBroken || Next() != '\0' ? null : result;
        }

        private char Next()
        {
            while (_position < text.Length && text[_position] is ' ' or '\t')
            {
                _position++;
            }

            return _position < text.Length ? text[_position] : '\0';
        }

        private bool Take(string mark)
        {
            if (Next() == '\0' || !text.AsSpan(_position).StartsWith(mark))
            {
                return false;
            }

            _position += mark.Length;
            return true;
        }

        private Func<long, long> Broken()
        {
            _isBroken = true;
            _position = text.Length;
            return static _ => 0;
        }

        private Func<long, long> Choice()
        {
            Func<long, long> condition = Operation(level: 0);
            if (!Take("?"))
            {
                return condition;
            }

            Func<long, long> first = Choice();
            if (!Take(":"))
            {
                return Broken();
            }

            Func<long, long> second = Choice();
            return number => condition(number) != 0 ? first(number) : second(number);
        }

        private Func<long, long> Operation(int level)
        {
            if (level == s_levels.Length)
            {
                return Value();
            }

            Func<long, long> left = Operation(level + 1);
            while (Array.Find(s_levels[level], match: Take) is { } mark)
            {
                left = Join(mark, left, right: Operation(level + 1));
            }

            return left;
        }

        private static Func<long, long> Join(string mark, Func<long, long> left, Func<long, long> right) => mark switch
        {
            "||" => number => left(number) != 0 || right(number) != 0 ? 1 : 0,
            "&&" => number => left(number) != 0 && right(number) != 0 ? 1 : 0,
            "==" => number => left(number) == right(number) ? 1 : 0,
            "!=" => number => left(number) != right(number) ? 1 : 0,
            "<=" => number => left(number) <= right(number) ? 1 : 0,
            ">=" => number => left(number) >= right(number) ? 1 : 0,
            "<" => number => left(number) < right(number) ? 1 : 0,
            ">" => number => left(number) > right(number) ? 1 : 0,
            "+" => number => checked(left(number) + right(number)),
            "-" => number => checked(left(number) - right(number)),
            "*" => number => checked(left(number) * right(number)),
            "/" => number => left(number) / right(number),
            _ => number => left(number) % right(number),
        };

        private Func<long, long> Value()
        {
            if (Take("("))
            {
                Func<long, long> inner = Choice();
                return Take(")") ? inner : Broken();
            }

            if (Take("!"))
            {
                Func<long, long> operand = Value();
                return number => operand(number) == 0 ? 1 : 0;
            }

            if (Take("n"))
            {
                return static number => number;
            }

            _ = Next();
            int start = _position;
            while (_position < text.Length && char.IsAsciiDigit(text[_position]))
            {
                _position++;
            }

            return long.TryParse(text.AsSpan(start, length: _position - start), style: NumberStyles.None, provider: CultureInfo.InvariantCulture, result: out long constant)
                ? _ => constant
                : Broken();
        }
    }
}
