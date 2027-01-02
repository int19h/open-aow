using System.Reflection;
using Aow.Game.Audio;
using Aow.Game.Text;
using Aow.Game.UI.Dialogs;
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

    [Fact]
    public void APosixLocaleFindsTheFolderWhoseTagUsesAHyphen()
    {
        string? previousDevice = LocalizationLanguage.DeviceTagForTests;
        IFileSystem previousFiles = RtlHost.Files;
        string previousStartup = LocalizationRuntime.StartupDirectory;
        DirectoryInfo folder = Directory.CreateTempSubdirectory("openaow-g536i-posix-");
        try
        {
            string game = Path.Combine(folder.FullName, "game");
            string user = Path.Combine(folder.FullName, "user");
            WriteLanguageFile(game, tag: "pt-BR");
            WriteLanguageFile(game, tag: "zh-TW");
            _ = Directory.CreateDirectory(user);
            RtlHost.Files = new LayeredFileSystem(game, userDirectory: user);
            LocalizationRuntime.StartupDirectory = game;
            JsonSettingsStore missing = new(Path.Combine(folder.FullName, "settings"));
            LocalizationLanguage.DeviceTagForTests = "pt_BR.UTF-8";
            Assert.Equal("pt-BR", actual: LocalizationRuntime.ReadTag(missing));
            LocalizationLanguage.DeviceTagForTests = "zh_TW";
            Assert.Equal("zh-TW", actual: LocalizationRuntime.ReadTag(missing));
            LocalizationLanguage.DeviceTagForTests = "de_DE@euro";
            Assert.Equal("de", actual: LocalizationRuntime.ReadTag(missing));
            LocalizationLanguage.DeviceTagForTests = "C.UTF-8";
            Assert.Equal(LocalizationLanguage.English, actual: LocalizationRuntime.ReadTag(missing));
            LocalizationLanguage.DeviceTagForTests = "POSIX";
            Assert.Equal(LocalizationLanguage.English, actual: LocalizationRuntime.ReadTag(missing));
        }
        finally
        {
            LocalizationLanguage.DeviceTagForTests = previousDevice;
            LocalizationRuntime.StartupDirectory = previousStartup;
            RtlHost.Files = previousFiles;
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void AFolderWhoseNameDiffersInCaseDoesNotCount()
    {
        string? previousDevice = LocalizationLanguage.DeviceTagForTests;
        IFileSystem previousFiles = RtlHost.Files;
        string previousStartup = LocalizationRuntime.StartupDirectory;
        DirectoryInfo folder = Directory.CreateTempSubdirectory("openaow-g536i-case-");
        try
        {
            string game = Path.Combine(folder.FullName, "game");
            string user = Path.Combine(folder.FullName, "user");
            WriteLanguageFile(game, tag: "pt-br");
            _ = Directory.CreateDirectory(user);
            RtlHost.Files = new LayeredFileSystem(game, userDirectory: user);
            LocalizationRuntime.StartupDirectory = game;
            JsonSettingsStore missing = new(Path.Combine(folder.FullName, "settings"));
            LocalizationLanguage.DeviceTagForTests = "pt-BR";
            Assert.Equal(LocalizationLanguage.English, actual: LocalizationRuntime.ReadTag(missing));
            LocalizationLanguage.DeviceTagForTests = "pt_BR.UTF-8";
            Assert.Equal(LocalizationLanguage.English, actual: LocalizationRuntime.ReadTag(missing));
        }
        finally
        {
            LocalizationLanguage.DeviceTagForTests = previousDevice;
            LocalizationRuntime.StartupDirectory = previousStartup;
            RtlHost.Files = previousFiles;
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void TheImportScreenAndTheGameAskOneLanguage()
    {
        string? previousDevice = LocalizationLanguage.DeviceTagForTests;
        ISettingsStore? previousSettings = RtlHost.Settings;
        IFileSystem previousFiles = RtlHost.Files;
        string previousStartup = LocalizationRuntime.StartupDirectory;
        DirectoryInfo folder = Directory.CreateTempSubdirectory("openaow-g536i-one-");
        try
        {
            string game = Path.Combine(folder.FullName, "game");
            string user = Path.Combine(folder.FullName, "user");
            WriteLanguageFile(game, tag: "pt-BR");
            _ = Directory.CreateDirectory(user);
            RtlHost.Files = new LayeredFileSystem(game, userDirectory: user);
            LocalizationRuntime.StartupDirectory = game;
            JsonSettingsStore missing = new(Path.Combine(folder.FullName, "settings"));
            RtlHost.Settings = null;
            LocalizationLanguage.DeviceTagForTests = "pt-BR";
            LanguageFiles.UseDeviceLanguage("pt-BR");
            Assert.Equal("pt-BR", actual: LocalizationRuntime.RunningTag);
            LanguageFiles.UseDeviceLanguage("pt_BR.UTF-8");
            Assert.Equal("pt-BR", actual: LocalizationRuntime.RunningTag);
            LocalizationLanguage.DeviceTagForTests = "pt_BR.UTF-8";
            Assert.Equal("pt-BR", actual: LocalizationRuntime.ReadTag(missing));

            ForgetKeptLanguage();
            LocalizationLanguage.DeviceTagForTests = "de";
            RtlHost.Settings = null;
            Assert.Equal("de", actual: LocalizationRuntime.RunningTag);
            Assert.Equal("de", actual: LocalizationRuntime.ReadTag(missing));
            LanguageFiles.UseDeviceLanguage("de");
            Assert.Equal("de", actual: LocalizationRuntime.RunningTag);

            ForgetKeptLanguage();
            LocalizationLanguage.DeviceTagForTests = "zh-TW";
            Assert.Equal(LocalizationLanguage.English, actual: LocalizationRuntime.ReadTag(missing));
            RtlHost.Settings = null;
            LanguageFiles.UseDeviceLanguage("zh-TW");
            Assert.Equal(LocalizationLanguage.English, actual: LocalizationRuntime.RunningTag);
            string kept = LocalizationRuntime.RunningTag;
            LanguageFiles.UseDeviceLanguage(null);
            Assert.Equal(kept, actual: LocalizationRuntime.RunningTag);
        }
        finally
        {
            ForgetKeptLanguage();
            LocalizationLanguage.DeviceTagForTests = previousDevice;
            RtlHost.Settings = previousSettings;
            LocalizationRuntime.StartupDirectory = previousStartup;
            RtlHost.Files = previousFiles;
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void OkSavesTheShownLanguageWhenNoneIsSaved()
    {
        string? previousDevice = LocalizationLanguage.DeviceTagForTests;
        ISettingsStore? previousSettings = RtlHost.Settings;
        GameEngine engine = EngineFixture.Engine;
        GameSettings previousRegistry = engine.Registry;
        DirectoryInfo folder = Directory.CreateTempSubdirectory("openaow-g536i-dialog-");
        UIContext ui = new(engine);
        using Component owner = new();
        SoundSystem? previousSound = AudioHost.SoundSystem;
        AudioHost.SoundSystem = null;
        try
        {
            LocalizationLanguage.DeviceTagForTests = "de";
            JsonSettingsStore store = new(folder.FullName);
            Assert.True(store.HasNoSavedLanguage);
            RtlHost.Settings = store;
            engine.Registry = new GameSettings();
            ForgetKeptLanguage();
            using IDisposable parkedMap = EngineFixture.UseMap(null);
            _ = ui.Add(new General(ui));
            MessageDialog message = ui.Add(new MessageDialog(ui));
            FillControls(message, owner);
            // The layout hides the message. FillControls builds the controls and does not run it.
            message.Window.Visible = false;
            GamePlayDialog dialog = ui.Add(new GamePlayDialog(ui));
            FillControls(dialog, owner);
            _ = dialog.MovementSpeedComboBox.Items.Add("Normal");
            _ = dialog.MovementSpeedComboBox.Items.Add("Fast");
            _ = dialog.MovementSpeedComboBox.Items.Add("Very fast");
            dialog.WindowShow();
            Assert.Equal("Deutsch", actual: dialog.LanguageComboBox.Items[dialog.LanguageComboBox.Selected]);
            Assert.Equal("de", actual: engine.Registry.ReadLanguageTag());
            Assert.Null(engine.Registry.ReadSavedLanguageTag());

            dialog.CancelClick();
            Assert.Null(engine.Registry.ReadSavedLanguageTag());
            Assert.True(store.HasNoSavedLanguage);

            dialog.WindowShow();
            dialog.OKBtnClick();
            Assert.False(message.Window.Visible);
            Assert.Equal("de", actual: engine.Registry.ReadSavedLanguageTag());
            Assert.False(store.HasNoSavedLanguage);
            LocalizationLanguage.DeviceTagForTests = "fr";
            Assert.Equal("de", actual: engine.Registry.ReadLanguageTag());
            Assert.Equal("de", actual: engine.Registry.ReadSavedLanguageTag());
        }
        finally
        {
            LocalizationLanguage.DeviceTagForTests = previousDevice;
            RtlHost.Settings = previousSettings;
            engine.Registry = previousRegistry;
            AudioHost.SoundSystem = previousSound;
            folder.Delete(recursive: true);
        }
    }

    private static void WriteLanguageFile(string game, string tag)
    {
        string directory = Path.Combine(game, "Text", tag);
        _ = Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "a.po"), contents: "msgid \"Hi\"\nmsgstr \"Oi\"\n");
    }

    // A kept language with no settings sticks while the settings stay null. A read against another store drops it.
    private static void ForgetKeptLanguage()
    {
        ISettingsStore? parked = RtlHost.Settings;
        RtlHost.Settings = new MemorySettingsStore();
        _ = LocalizationRuntime.RunningTag;
        RtlHost.Settings = parked;
    }

    private static void FillControls(object dialog, Component owner)
    {
        foreach (PropertyInfo property in dialog.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            if (property.GetIndexParameters().Length != 0 || property.GetSetMethod(nonPublic: true) is null || !typeof(Component).IsAssignableFrom(property.PropertyType) || property.GetValue(dialog) is not null)
            {
                continue;
            }

            ConstructorInfo? constructor = property.PropertyType.GetConstructor([typeof(Component)]);
            MethodInfo? setter = property.GetSetMethod(nonPublic: true);
            if (constructor is null || setter is null)
            {
                continue;
            }

            _ = setter.Invoke(obj: dialog, parameters: [constructor.Invoke([owner])]);
        }
    }
}
