using Aow.Rtl;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Console;

namespace Aow.Platform.Logging;

public static class HostLogging
{
    public static ILoggerFactory Create(string defaultDirectory, bool honorEnvironmentOverrides = true)
    {
        FileLoggerSettings settings = FileLoggerSettings.FromEnvironment(defaultDirectory, honorOverrides: honorEnvironmentOverrides);
        List<StartupNote> errors = [];
        if (settings.StartupError is not null)
        {
            errors.Add(new StartupNote(LogLevel.Error, Text: settings.StartupError));
        }

        FileLoggerProvider? fileProvider = null;
        try
        {
            fileProvider = new FileLoggerProvider(settings);
            if (fileProvider.StartupError is not null)
            {
                errors.Add(new StartupNote(LogLevel.Error, Text: fileProvider.StartupError));
            }
        }
        catch (Exception error)
        {
            errors.Add(new StartupNote(LogLevel.Error, Text: $"File logging is unavailable: {error.Message}"));
        }

        // The console is optional. Its failure used to dispose the file and retry the same setup, so the file never opened.
        bool consoleReady = false;
        ILoggerFactory factory;
        try
        {
            factory = LoggerFactory.Create(builder =>
            {
                _ = builder.SetMinimumLevel(LogLevel.Debug);
                _ = TryOptional(SetConsoleEncoding, errors, label: "The console encoding was not set");
                consoleReady = TryOptional(() => AddConsole(builder), errors, label: "The console log is unavailable");
                if (fileProvider is not null)
                {
                    _ = builder.AddProvider(fileProvider);
                }
            });
        }
        catch (Exception error)
        {
            errors.Add(new StartupNote(LogLevel.Error, Text: $"The logging providers failed: {error.Message}"));
            consoleReady = false;
            (factory, fileProvider) = CreateFileOnly(fileProvider, errors);
        }

        if (fileProvider is not null)
        {
            DrawFault.LogPath = fileProvider.FilePath;
        }

        WriteStartupErrors(factory, errors, anyProvider: consoleReady || fileProvider is not null);
        return new OwnedLoggerFactory(factory, fileProvider);
    }

    // The provider comes back null when its log cannot open.
    private static (ILoggerFactory Factory, FileLoggerProvider? FileProvider) CreateFileOnly(FileLoggerProvider? fileProvider, List<StartupNote> errors)
    {
        if (fileProvider is null)
        {
            return (NullLoggerFactory.Instance, null);
        }

        try
        {
            return (LoggerFactory.Create(builder =>
            {
                _ = builder.SetMinimumLevel(LogLevel.Debug);
                _ = builder.AddProvider(fileProvider);
            }), fileProvider);
        }
        catch (Exception error)
        {
            errors.Add(new StartupNote(LogLevel.Error, Text: $"The logging providers failed: {error.Message}"));
            fileProvider.Dispose();
            return (NullLoggerFactory.Instance, null);
        }
    }

    private static void WriteStartupErrors(ILoggerFactory factory, List<StartupNote> errors, bool anyProvider)
    {
        if (errors.Count == 0)
        {
            return;
        }

        if (!anyProvider || factory is NullLoggerFactory)
        {
            WriteStandardError(errors);
            return;
        }

        ILogger logger = factory.CreateLogger("OpenAoW.Startup");
        foreach (StartupNote note in errors)
        {
            if (note.Level == LogLevel.Warning)
            {
                HostLog.Warning(logger, text: note.Text);
            }
            else
            {
                HostLog.Error(logger, text: note.Text);
            }
        }
    }

    private static void WriteStandardError(List<StartupNote> errors)
    {
        try
        {
            foreach (StartupNote note in errors)
            {
                Console.Error.WriteLine(note.Text);
            }
        }
        catch (Exception)
        {
            // The system log is the last place. A failure of this write has nowhere left to go.
        }
    }

    private sealed class OwnedLoggerFactory(ILoggerFactory inner, FileLoggerProvider? fileProvider) : ILoggerFactory
    {
        public ILogger CreateLogger(string categoryName) => inner.CreateLogger(categoryName);

        public void AddProvider(ILoggerProvider provider) => inner.AddProvider(provider);

        public void Dispose()
        {
            try
            {
                inner.Dispose();
            }
            finally
            {
                fileProvider?.Dispose();
            }
        }
    }

    // The frame log is read as UTF-8. The console writer uses UTF-8 so a character outside the system code page stays a valid sequence.
    // A process with no console has no code page to set. A test replaces this step and throws the platform refusal.
    private static readonly AsyncLocal<Action?> s_consoleEncodingForTests = new();

    private static Action? ConsoleEncodingForTests
    {
        get => s_consoleEncodingForTests.Value;
        set => s_consoleEncodingForTests.Value = value;
    }

    // A test replaces the console providers. The file provider is registered on its own and stays.
    private static readonly AsyncLocal<Action?> s_consoleProviderForTests = new();

    private static Action? ConsoleProviderForTests
    {
        get => s_consoleProviderForTests.Value;
        set => s_consoleProviderForTests.Value = value;
    }

    private static void SetConsoleEncoding()
    {
        Action? prepare = ConsoleEncodingForTests;
        if (prepare is not null)
        {
            prepare();
            return;
        }

        Console.OutputEncoding = new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
    }

    private static void AddConsole(ILoggingBuilder builder)
    {
        Action? prepare = ConsoleProviderForTests;
        if (prepare is not null)
        {
            prepare();
            return;
        }

        _ = builder.AddFilter<ConsoleLoggerProvider>(category: null, level: LogLevel.Information);
        _ = builder.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Warning);
        _ = builder.AddSimpleConsole(options =>
        {
            options.ColorBehavior = LoggerColorBehavior.Disabled;
            options.IncludeScopes = false;
            options.SingleLine = true;
            options.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fff'Z' ";
            options.UseUtcTimestamp = true;
        });
    }

    private static bool TryOptional(Action action, List<StartupNote> errors, string label)
    {
        try
        {
            action();
            return true;
        }
        catch (Exception error)
        {
            errors.Add(new StartupNote(LogLevel.Warning, Text: $"{label}: {error.Message}"));
        }

        return false;
    }

    private readonly record struct StartupNote(LogLevel Level, string Text);
}
