namespace Aow.Rtl.Localize;

/// <summary>
/// The case of a translated word on the screen. English folds the letters A to Z. Another language keeps the case its
/// translator wrote.
/// </summary>
public static class ShownCase
{
    public static string Lower(string text)
    {
        string primary = LocalizationLanguage.Primary(LocalizationRuntime.RunningTag);
        return LocalizationLanguage.TagComparer.Equals(primary, LocalizationLanguage.English)
            ? DelphiTextCompare.LowerCase(text)
            : text;
    }
}
