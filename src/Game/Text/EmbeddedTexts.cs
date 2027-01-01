using System.Collections.Immutable;
using Aow.Formats;
using Aow.Formats.Texts;
using Aow.Rtl;
using Aow.Rtl.Localize;

namespace Aow.Game.Text;

/// <summary>The texts that the port ships for its five languages.</summary>
internal static class EmbeddedTexts
{
    private static readonly Dictionary<string, Lazy<ImmutableArray<TextEntry>>> s_entries = new[] { "en", "de", "fr", "es", "it" }
        .ToDictionary(tag => tag, elementSelector: tag => new Lazy<ImmutableArray<TextEntry>>(() => Load(tag)), comparer: LocalizationLanguage.TagComparer);

    /// <summary>The entries of the language. A language that the port does not ship has none.</summary>
    internal static ImmutableArray<TextEntry> Entries(string tag) => s_entries.GetValueOrDefault(tag)?.Value ?? [];

    private static ImmutableArray<TextEntry> Load(string tag)
    {
        try
        {
            return Read(tag).Entries;
        }
        catch (ConversionException error)
        {
            HostLog.Warning(RtlHost.Logger, text: error.Diagnostic.ToString());
            return [];
        }
    }

    internal static PoFile Read(string tag)
    {
        string name = $"Aow.Game.Text.{tag}.openaow.po";
        using Stream stream = typeof(PortText).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Missing embedded resource {name}.");
        return PoFile.Read(stream, file: name);
    }
}
