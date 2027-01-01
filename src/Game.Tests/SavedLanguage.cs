using Aow.Rtl.Localize;

namespace Aow.Game.Tests;

/// <summary>Runs a part of a test with another saved language. Every other setting stays in the store of the test.</summary>
internal sealed class SavedLanguage : IDisposable
{
    private readonly ISettingsStore? _previous = RtlHost.Settings;

    public SavedLanguage(GameSettings.Language language) => RtlHost.Settings = new Store(_previous ?? new MemorySettingsStore(), language: language);

    public void Dispose() => RtlHost.Settings = _previous;

    private sealed class Store(ISettingsStore settings, GameSettings.Language language) : ISettingsStore
    {
        // The tag of the settings is stronger than the number, so the store answers for both.
        public object? Read(string key) => key switch
        {
            LocalizationRuntime.LanguageKey => (int)language,
            LocalizationRuntime.LanguageTagKey => LocalizationLanguage.Tag((int)language),
            _ => settings.Read(key),
        };

        public void Write(string key, object value) => settings.Write(key, value: value);
    }
}
