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
        public object? Read(string key) => key == LocalizationRuntime.LanguageKey ? (int)language : settings.Read(key);

        public void Write(string key, object value) => settings.Write(key, value: value);
    }
}
