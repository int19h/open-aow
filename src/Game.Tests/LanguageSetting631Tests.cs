using Aow.Rtl.Localize;

namespace Aow.Game.Tests;

// Issue 631. A stored language keeps the name of GameSettings.Language. There is no language list on a settings screen.
[Collection("Engine")]
public sealed class LanguageSetting631Tests
{
    [Fact]
    public void StoredLanguageKeepsTheEnumName()
    {
        ISettingsStore? previous = RtlHost.Settings;
        RtlHost.Settings = new MemorySettingsStore();
        try
        {
            GameSettings settings = new();
            settings.WriteLanguage(GameSettings.Language.Spanish);
            Assert.Equal(GameSettings.Language.Spanish, settings.ReadLanguage());
            Assert.Equal(4, (int)settings.ReadLanguage());
            Assert.Equal(5, LocalizationLanguage.Column((int)settings.ReadLanguage()));

            settings.WriteLanguage(GameSettings.Language.Italian);
            Assert.Equal(GameSettings.Language.Italian, settings.ReadLanguage());
            Assert.Equal(5, (int)settings.ReadLanguage());
            Assert.Equal(4, LocalizationLanguage.Column((int)settings.ReadLanguage()));

            settings.WriteLanguage(GameSettings.Language.German);
            Assert.Equal(2, LocalizationLanguage.Column((int)settings.ReadLanguage()));
            settings.WriteLanguage(GameSettings.Language.French);
            Assert.Equal(3, LocalizationLanguage.Column((int)settings.ReadLanguage()));
            settings.WriteLanguage(GameSettings.Language.English);
            Assert.Equal(GameSettings.Language.English, settings.ReadLanguage());
            Assert.Equal(1, LocalizationLanguage.Column((int)settings.ReadLanguage()));
        }
        finally
        {
            RtlHost.Settings = previous;
        }
    }
}
