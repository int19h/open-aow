using System.Runtime.CompilerServices;
using Aow.Formats;
using Aow.Formats.Texts;
using Aow.Rtl;
using Aow.Rtl.Localize;

namespace Aow.Game.Text;

internal static class EmbeddedTexts
{
    [ModuleInitializer]
    internal static void Install()
    {
        foreach (string tag in new[] { "en", "de", "fr", "es", "it" })
        {
            // Register before any form loads. Read on first use, once the host has installed its logger.
            LocalizationRuntime.Install(tag, load: () => Load(tag));
        }
    }

    private static IEnumerable<TextEntry> Load(string tag)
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
