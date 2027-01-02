using Aow.Platform;
using Aow.Rtl.Localize;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 536. A missing settings file and a damaged one start in the same language, the language of the device or of a
/// folder of the installed game. The message about the damaged file stays. A saved number keeps its meaning.
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class FirstStartLanguageTests
{
    [Fact]
    public void ADamagedSettingsFileStartsLikeAMissingOne()
    {
        string? previousDevice = LocalizationLanguage.DeviceTagForTests;
        ISettingsStore? previousSettings = RtlHost.Settings;
        DirectoryInfo folder = Directory.CreateTempSubdirectory("openaow-g536i-");
        try
        {
            LocalizationLanguage.DeviceTagForTests = "de-DE";
            JsonSettingsStore missing = new(folder.FullName);
            Assert.True(missing.HasNoSavedLanguage);
            Assert.Equal("de", LocalizationRuntime.ReadTag(missing));
            RtlHost.Settings = missing;
            Assert.Equal("de", new GameSettings().ReadLanguageTag());

            string file = Path.Combine(folder.FullName, "settings.json");
            File.WriteAllText(file, contents: "{ not");
            JsonSettingsStore damaged = new(folder.FullName);
            Assert.True(damaged.HasNoSavedLanguage);
            _ = Assert.NotNull(damaged.TakeRefusedFile());
            Assert.Equal("de", LocalizationRuntime.ReadTag(damaged));
            RtlHost.Settings = damaged;
            Assert.Equal("de", new GameSettings().ReadLanguageTag());

            damaged.Write(LocalizationRuntime.LanguageKey, value: 0);
            Assert.False(damaged.HasNoSavedLanguage);
            Assert.Equal("en", LocalizationRuntime.ReadTag(damaged));
            damaged.Write(LocalizationRuntime.LanguageKey, value: 3);
            Assert.Equal("fr", LocalizationRuntime.ReadTag(damaged));

            ISettingsStore memory = new MemorySettingsStore();
            Assert.False(memory.HasNoSavedLanguage);
            Assert.Equal("en", LocalizationRuntime.ReadTag(memory));
        }
        finally
        {
            LocalizationLanguage.DeviceTagForTests = previousDevice;
            RtlHost.Settings = previousSettings;
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void ALanguageFolderOfTheInstalledGameStartsTheGame()
    {
        string? previousDevice = LocalizationLanguage.DeviceTagForTests;
        IFileSystem previousFiles = RtlHost.Files;
        string previousStartup = LocalizationRuntime.StartupDirectory;
        DirectoryInfo folder = Directory.CreateTempSubdirectory("openaow-g536i-text-");
        try
        {
            string game = Path.Combine(folder.FullName, "game");
            string user = Path.Combine(folder.FullName, "user");
            _ = Directory.CreateDirectory(Path.Combine(game, "Text", "pt-BR"));
            _ = Directory.CreateDirectory(user);
            File.WriteAllText(Path.Combine(game, "Text", "pt-BR", "a.po"), contents: "msgid \"Hi\"\nmsgstr \"Oi\"\n");
            RtlHost.Files = new LayeredFileSystem(game, userDirectory: user);
            LocalizationRuntime.StartupDirectory = game;
            LocalizationLanguage.DeviceTagForTests = "pt-BR";
            JsonSettingsStore missing = new(Path.Combine(folder.FullName, "settings"));
            Assert.Equal("pt-BR", LocalizationRuntime.ReadTag(missing));
            LocalizationLanguage.DeviceTagForTests = "nl";
            Assert.Equal(LocalizationLanguage.English, LocalizationRuntime.ReadTag(missing));
        }
        finally
        {
            LocalizationLanguage.DeviceTagForTests = previousDevice;
            LocalizationRuntime.StartupDirectory = previousStartup;
            RtlHost.Files = previousFiles;
            folder.Delete(recursive: true);
        }
    }
}
