using Aow.Rtl.Host;
using Aow.Rtl.Localize;

namespace Aow.Platform.Import;

/// <summary>An import that did not succeed. The message is the English sentence for the log.</summary>
/// <param name="text">A text of <see cref="ImportText"/>.</param>
/// <param name="innerException">The error behind it.</param>
/// <param name="value">What stands in the place <c>%0:s</c> of the text.</param>
/// <param name="showsReason">Whether the reason of <paramref name="innerException"/> follows as a paragraph of its own.</param>
public sealed class GameImportException(string text, Exception? innerException = null, string value = "", bool showsReason = false)
    : Exception(Sentence(PortMessage.FormatEnglish(text, arguments: [value]), reason: showsReason ? innerException?.Message : null), innerException)
{
    /// <summary>The refusal for a file that the system of the phone does not hand over.</summary>
    public static GameImportException NotOpened(string system) => new(ImportText.NotOpened, value: system);

    /// <summary>The sentence for the player.</summary>
    public string PlayerMessage { get; } = Sentence(PortMessage.Format(text, arguments: [value]), reason: showsReason && innerException is not null ? PlayerFiles.Reason(innerException, other: "") : null);

    private static string Sentence(string sentence, string? reason) => string.IsNullOrEmpty(reason) ? sentence : $"{sentence}\n\n{reason}";
}
