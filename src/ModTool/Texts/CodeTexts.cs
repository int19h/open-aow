using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Runtime.CompilerServices;
using Aow.Game;
using Aow.Platform;
using Aow.Rtl.Localize;

namespace Aow.ModTool.Texts;

/// <summary>
/// The names of the texts in the code of the game, such as <c>ResStr/GameText.HillText</c>. The name tells the translator
/// what a text is for, and it stays when the wording changes. The game does not look for it.
/// </summary>
internal static class CodeTexts
{
    private const string PropertyFieldStart = "<";
    private const string StaticFieldStart = "s_";

    /// <summary>The places of each text, from the started game. Both texts of a <see cref="PluralText"/> have its place.</summary>
    public static ILookup<string, string> Read()
        => Fields()
            .SelectMany(field => field.GetValue(null) switch
            {
                string text => [text],
                PluralText plural => plural.Singular == plural.Plural ? [plural.Singular] : [plural.Singular, plural.Plural],
                _ => Array.Empty<string>(),
            }, resultSelector: (field, text) => (Text: (string?)text, Name: $"{GameTexts.Messages}/{TypeName(field.DeclaringType!)}.{MemberName(field)}"))
            .Where(text => text.Text is { Length: > 0 })
            .OrderBy(text => text.Name, comparer: StringComparer.Ordinal)
            .ToLookup(text => GameTexts.Lines(text.Text!), elementSelector: text => text.Name);

    /// <summary>The texts with a number in them that the game asks the original for, with a line feed for each line break.</summary>
    public static IReadOnlyList<PluralText> Plurals()
        => [.. Fields().Select(field => field.GetValue(null)).OfType<PluralText>().Select(text => new PluralText(GameTexts.Lines(text.Singular), Plural: GameTexts.Lines(text.Plural))).Distinct()];

    /// <summary>The texts that the game also asks for without a number.</summary>
    internal static IEnumerable<string> SingleTexts() => Fields().Select(field => field.GetValue(null)).OfType<string>();

    private static IEnumerable<FieldInfo> Fields()
        => typeof(GameEngine).Assembly.GetTypes()
            .Where(type => !type.ContainsGenericParameters && !type.IsEnum && type.GetCustomAttribute<PortTextsAttribute>() is null)
            .SelectMany(type => type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            .Where(field => (field.FieldType == typeof(string) || field.FieldType == typeof(PluralText)) && (field.IsLiteral || field.IsInitOnly));

    /// <summary>Each text that stands in the code, also one inside a method, which has no name.</summary>
    public static IReadOnlySet<string> Literals()
    {
        HashSet<string> texts = [];
        foreach (Assembly assembly in new[] { typeof(GameEngine).Assembly, typeof(TextPlace).Assembly, typeof(MainForm).Assembly })
        {
            using PEReader program = new(File.OpenRead(assembly.Location));
            MetadataReader metadata = program.GetMetadataReader();
            for (UserStringHandle handle = metadata.GetNextHandle(default(UserStringHandle)); !handle.IsNil; handle = metadata.GetNextHandle(handle))
            {
                _ = texts.Add(GameTexts.Lines(metadata.GetUserString(handle)));
            }
        }

        return texts;
    }

    private static string TypeName(Type type) => type.DeclaringType is { } outer ? $"{TypeName(outer)}.{type.Name}" : type.Name;

    // The field behind a property has the name of the property between two signs.
    private static string MemberName(FieldInfo field)
        => field.GetCustomAttribute<CompilerGeneratedAttribute>() is not null && field.Name.StartsWith(PropertyFieldStart, comparisonType: StringComparison.Ordinal)
            ? field.Name[1..field.Name.IndexOf('>')]
            : field.Name.StartsWith(StaticFieldStart, comparisonType: StringComparison.Ordinal) ? $"{char.ToUpperInvariant(field.Name[2])}{field.Name[3..]}" : field.Name;
}
