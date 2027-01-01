namespace Aow.Rtl.Localize;

/// <summary>
/// A message of the port in the language of the player. A lookup that fails and a translation with a broken
/// placeholder give the English text, so a report of a fault can use it before the catalog exists and in a
/// start that failed. The caller writes its log lines from the English text.
/// </summary>
public static class PortMessage
{
    public static string Translate(string text)
    {
        try
        {
            return LocalizationRuntime.TranslatePortText(text);
        }
        catch (Exception error)
        {
            NoteFailure(error);
            return text;
        }
    }

    /// <summary>Fills the numbered places of the text (<c>%0:s</c>). A translation can put them in another order.</summary>
    public static string Format(string text, params ReadOnlySpan<FormatArg> arguments)
    {
        string translated = Translate(text);
        try
        {
            return DelphiFormat.Format(translated, args: arguments);
        }
        catch (FormatException error) when (translated != text)
        {
            NoteFailure(error);
            return DelphiFormat.Format(text, args: arguments);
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
