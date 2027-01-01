using System.Collections.Immutable;

namespace Aow.Rtl.Localize;

public readonly record struct TextEntry(string Text, string Translation, ImmutableArray<string> References,
    ImmutableArray<string> Flags, string? Label = null, string? Plural = null, ImmutableArray<string> PluralTranslations = default);
