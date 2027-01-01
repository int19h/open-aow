using Aow.Rtl.Localize;

namespace Aow.Platform.Import;

/// <summary>An import that did not succeed. The message is the English sentence for the log.</summary>
/// <param name="text">A text of <see cref="ImportText"/>.</param>
/// <param name="value">What stands in the place <c>%0:s</c> of the text.</param>
/// <param name="reason">The message of the system. It is a paragraph of its own and is not translated.</param>
public sealed class GameImportException(string text, Exception? innerException = null, string value = "", string reason = "")
    : Exception(Sentence(PortMessage.FormatEnglish(text, arguments: [value]), reason), innerException)
{
    /// <summary>The refusal for a file that the system of the phone does not hand over.</summary>
    public static GameImportException NotOpened(string system) => new(ImportText.NotOpened, value: system);

    /// <summary>The sentence for the player.</summary>
    public string PlayerMessage { get; } = Sentence(PortMessage.Format(text, arguments: [value]), reason);

    private static string Sentence(string sentence, string reason) => reason.Length == 0 ? sentence : $"{sentence}\n\n{reason}";
}
