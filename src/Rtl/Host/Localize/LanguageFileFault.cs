namespace Aow.Rtl.Localize;

/// <summary>
/// A sentence for the player about a language file. The text is one of the port, and its translation waits until the sentence
/// is shown, because the texts of the language are not there while its files are read.
/// </summary>
public sealed class LanguageFileFault(string text, params string[] values)
{
    internal string Sentence() => PortMessage.Format(text, arguments: [.. values.Select(static value => new FormatArg(value))]);
}
