namespace Aow.Rtl.Localize;

/// <summary>
/// A text of the port in the language of the running game. Every text of the port comes from here. A lookup that fails and a translation with a broken
/// placeholder give the English text, so a report of a fault can use it before the catalog exists and in a
/// start that failed. The caller writes its log lines from the English text.
/// </summary>
public static class PortMessage
{
    public static string Translate(string text)
    {
        try
        {
            return LocalizationRuntime.Catalog(LocalizationRuntime.RunningTag).Translate(text, place: new(TextPlace.PortDomain));
        }
        catch (Exception error)
        {
            NoteFailure(error);
            return text;
        }
    }

    /// <summary>
    /// Fills the numbered places of the text (<c>%0:s</c>). A translation can put them in another order. Values that do not
    /// fit the translation give the English sentence, and values that do not fit that either give the English text as it is.
    /// </summary>
    public static string Format(string text, params ReadOnlySpan<FormatArg> arguments)
        => Fill(Translate(text), text: text, arguments: arguments);

    /// <summary>
    /// The same for a text with a number in it. The language picks its form by the number, and the number is one of the values
    /// too.
    /// </summary>
    public static string FormatPlural(PluralText text, long count, params ReadOnlySpan<FormatArg> arguments)
    {
        string english = text.English(count);
        string translated;
        try
        {
            translated = LocalizationRuntime.Catalog(LocalizationRuntime.RunningTag).Plural(text.Singular, text.Plural, count, place: new(TextPlace.PortDomain));
        }
        catch (Exception error)
        {
            NoteFailure(error);
            translated = english;
        }

        return Fill(translated, text: english, arguments: arguments);
    }

    private static string Fill(string translated, string text, ReadOnlySpan<FormatArg> arguments)
    {
        try
        {
            return DelphiFormat.Format(translated, args: arguments);
        }
        catch (Exception error)
        {
            NoteFailure(error);
            return translated == text ? text : Filled(text, arguments: arguments) ?? text;
        }
    }

    /// <summary>The English sentence for a line of the log. Values that do not fit give the text as it is.</summary>
    public static string FormatEnglish(string text, params ReadOnlySpan<FormatArg> arguments) => Filled(text, arguments: arguments) ?? text;

    private static string? Filled(string text, ReadOnlySpan<FormatArg> arguments)
    {
        try
        {
            return DelphiFormat.Format(text, args: arguments);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static void NoteFailure(Exception error)
    {
        try
        {
            HostLog.HostError(RtlHost.Logger, error: error, location: nameof(PortMessage));
        }
        catch
        {
            // The message of the player does not depend on the log.
        }
    }
}
