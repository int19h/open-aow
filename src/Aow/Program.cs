using Aow.Platform;
using Aow.Platform.Import;
using Aow.Platform.Logging;
using Aow.Rtl;
using Aow.Rtl.Host;
using Microsoft.Extensions.Logging;

namespace Aow;

internal static class Program
{
    public static int Main(string[] arguments)
    {
        ProcessSafety.Initialize();
        GameReadFailures.Open();
        DisplayModeRequest requestedMode = DisplayModeRequest.Read(arguments);
        if (requestedMode.Conflict)
        {
            WriteUsage(Console.Error);
            return 1;
        }

        DisplaySizeRequest requestedSize = DisplaySizeRequest.Read(arguments);
        if (requestedSize.Error is { } sizeError)
        {
            Console.Error.WriteLine(sizeError);
            WriteUsage(Console.Error);
            return 1;
        }

        SeatRequest? requestedSeat;
        try
        {
            requestedSeat = SeatRequest.From(Value(arguments, name: SeatRequest.SeatSwitch), directory: Value(arguments, name: SeatRequest.FilesSwitch), waitSeconds: Value(arguments, name: SeatRequest.WaitSwitch), defaultWaitLimit: SeatRequest.DefaultWaitLimit, lastDay: Value(arguments, name: SeatRequest.LastDaySwitch));
        }
        catch (ArgumentException error)
        {
            Console.Error.WriteLine(error.Message);
            WriteUsage(Console.Error);
            return 1;
        }

        using ILoggerFactory loggerFactory = HostLogging.Create(LogDirectory(arguments), honorEnvironmentOverrides: !IsToolRun(arguments));
        GlobalExceptionHandlers.Install(loggerFactory);
        RtlHost.LoggerFactory = loggerFactory;
        if (GateSwitches.CultureError("OpenAoW") is { } culture)
        {
            Console.Error.WriteLine(culture);
            return 1;
        }
        GateSwitches.Enter("Game", arguments);
        StreamWriter? fileLog = null;
        bool playing = false;
        try
        {
            if (Value(arguments, name: "--file-log") is { } fileLogPath)
            {
                // own-formats.md 4.2: every open and write at the file boundary, refusals included.
                StreamWriter log = fileLog = new StreamWriter(Path.GetFullPath(fileLogPath), append: false, encoding: new System.Text.UTF8Encoding(false));
                Game.Saves.FileBoundary.Log = record =>
                {
                    log.Write($"{record.ToJson()}\n");
                    log.Flush();
                };
            }
            if (arguments.Contains("--verify"))
            {
                return Verification.Run(RequireGameRoot(arguments), sourceRoot: Value(arguments, name: "--source-root"));
            }

            if (arguments.Contains("--verify-frame-inputs"))
            {
                return FrameFixtureChecks.Run(RequireGameRoot(arguments));
            }

            if (arguments.Contains("--verify-pacing"))
            {
                return PacingVerification.Run(Value(arguments, name: "--out") ?? throw new ArgumentException("--verify-pacing requires --out PATH"));
            }

            if (arguments.Contains("--verify-sdl"))
            {
                return SdlVerification.Run();
            }

            if (arguments.Contains("--smoke-test"))
            {
                return FrameFixture.Run(RequireFixtures(arguments), name: "title-60", gameRoot: RequireGameRoot(arguments),
                    // In-tree output is three directories deep: artifacts/bin or artifacts/publish, then the project, then the configuration.
                    output: Value(arguments, name: "--out") ?? Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "obj", "smoke", Guid.NewGuid().ToString("N")),
                    frameLimit: int.Parse(Value(arguments, name: "--frames") ?? "3"));
            }

            if (Value(arguments, name: "--fixture") is { } fixture)
            {
                return FrameFixture.Run(RequireFixtures(arguments), name: fixture, gameRoot: RequireGameRoot(arguments),
                    output: Value(arguments, name: "--out") ?? throw new ArgumentException("--fixture requires --out PATH"));
            }

            if (arguments.Contains("--help"))
            {
                WriteUsage(Console.Out);
                return 0;
            }
            string? single = Value(arguments, name: "--single-directory");
            if (single is not null && Value(arguments, name: "--user-data") is not null)
            {
                throw new ArgumentException("Choose one user data option.");
            }

            string root = single ?? RequireGameRoot(arguments);

            int scale = requestedSize.Scale(Value(arguments, name: "--scale"));
            int frames = int.Parse(Value(arguments, name: "--frames") ?? "0");
            if (frames < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(frames));
            }

            // A mode from the command line, the device's included, applies to this run only.
            bool? fullscreen = requestedSize.Fullscreen(requestedMode.Fullscreen);
            // Set before Create. A file that fails while the engine starts is still told after the host
            // is gone. A tool run returns above and stays silent.
            playing = true;
            using SdlHost host = SdlHost.ForPlayer(root, userDirectory: single ?? Value(arguments, name: "--user-data"), scale, fullscreen: fullscreen, vsync: arguments.Contains("--no-vsync") ? false : null, loggerFactory: loggerFactory, displayModeForced: fullscreen is not null, minimumImage: (requestedSize.MinimumWidth, requestedSize.MinimumHeight), scaleForced: requestedSize.Device is not null || Value(arguments, name: "--scale") is not null);
            RtlHost.InstallHost(host);
            using MainForm form = MainForm.Create(host.Display, argument: arguments.FirstOrDefault(MainForm.IsSaveName) ?? "", mute: arguments.Contains("--mute"), audioOutput: true, playIntro: true, allowsResume: frames == 0 && requestedSeat is null);
            if (requestedSeat is not null)
            {
                form.WatchSeat(requestedSeat);
            }

            // Create presents the first frame. A game file that did not read is one message, then the title.
            if (ImportScreenText.DesktopDamagedFiles() is { } damaged)
            {
                LegacyApplication.ShowMessage(damaged);
            }

            // Create has returned. An error while the program closes is a log line.
            playing = false;

            ImportScreenText.WatchLateFiles(root, offerAgain: false);
            try
            {
                form.Run(frames);
            }
            catch (Exception error)
            {
                HostLog.HostError(loggerFactory.CreateLogger("OpenAoW"), error: error, location: "Program.Main");
                return 1;
            }

            Console.WriteLine($"Title scene: presented {form.Display.PresentedFrames} frames, mute={arguments.Contains("--mute")}");
            return 0;
        }
        catch (Exception error)
        {
            HostLog.HostError(loggerFactory.CreateLogger("OpenAoW"), error: error, location: "Program.Main");
            if (ImportScreenText.DesktopOuterMessage(playing, error: error) is { } text)
            {
                try
                {
                    HostErrorBox.Show(text);
                }
                catch (Exception shown)
                {
                    HostLog.HostError(loggerFactory.CreateLogger("OpenAoW"), error: shown, location: "Program.Main");
                }
            }

            return 1;
        }
        finally
        {
            Game.Saves.FileBoundary.Log = null;
            fileLog?.Dispose();
        }
    }

    private static string RequireGameRoot(string[] arguments)
        => ConfiguredPaths.RequireGameRoot(Value(arguments, name: "--game-root"));

    private static string RequireFixtures(string[] arguments)
        => ConfiguredPaths.RequireFrameFixtures(Value(arguments, name: "--fixtures"));

    private static string? Value(string[] arguments, string name)
    {
        int index = Array.IndexOf(arguments, value: name);
        return index < 0 ? null : index + 1 < arguments.Length ? arguments[index + 1] : throw new ArgumentException($"Missing value for {name}");
    }

    private static bool IsToolRun(string[] arguments) => arguments.Contains("--fixture") || arguments.Contains("--smoke-test") || arguments.Any(argument => argument.StartsWith("--verify", comparisonType: StringComparison.Ordinal));

    private static string LogDirectory(string[] arguments)
    {
        try
        {
            string? output = OptionalValue(arguments, name: "--out");
            if (arguments.Contains("--fixture") || arguments.Contains("--smoke-test") || IsToolRun(arguments))
            {
                return output is null ? Path.Combine(AppContext.BaseDirectory, "logs") : Path.GetFullPath(output);
            }

            string? directory = OptionalValue(arguments, name: "--single-directory") ?? OptionalValue(arguments, name: "--user-data");
            return directory is null ? SdlHost.DefaultUserDirectory() : Path.GetFullPath(directory);
        }
        catch
        {
            return SdlHost.DefaultUserDirectory();
        }
    }

    private static string? OptionalValue(string[] arguments, string name)
    {
        int index = Array.IndexOf(arguments, value: name);
        return index >= 0 && index + 1 < arguments.Length ? arguments[index + 1] : null;
    }

    private static void WriteUsage(TextWriter writer)
    {
        writer.WriteLine($"OpenAoW [--game-root PATH] [--user-data PATH | --single-directory PATH] [--scale N] [--fullscreen] [--windowed] [--min-size WIDTHxHEIGHT] [--target-device NAME] [--no-vsync] [--mute] [--smoke-test --fixtures PATH] [--frames N] [--file-log PATH] {SeatRequest.Usage}");
        writer.WriteLine("Passing --fullscreen and --windowed together is refused.");
        writer.WriteLine("--min-size is the smallest game image of the window in game pixels, 640x480 by default, from 320x200 to 16384x16384. The window starts at that size.");
        writer.WriteLine("--target-device sets the defaults of --min-size, --scale and --windowed for a device. The switches themselves win over it. Devices:");
        foreach (TargetDevice device in TargetDevice.All)
        {
            writer.WriteLine($"  {device.Name}: --min-size {device.MinimumWidth}x{device.MinimumHeight} --scale {device.Scale} {(device.Fullscreen ? "--fullscreen" : "--windowed")}");
        }

        writer.WriteLine($"{SeatRequest.SeatSwitch} lets another program play the human player NUMBER of a local game with classic turns. The game writes {FileSeatExchange.RequestName} to the folder and waits for {FileSeatExchange.ReplyName}. A panel shows the orders. {SeatRequest.WaitSwitch} sets the seconds that the seat waits on one day before the game ends its turn, 0 for no limit, {SeatRequest.DefaultWaitLimit.TotalSeconds} without the switch. A paused seat waits without a limit. {SeatRequest.LastDaySwitch} ends the match after a day with a score. The result lies beside the journal in the folder.");
        writer.WriteLine("OpenAoW --verify [--game-root PATH] [--source-root RECOVERED_DELPHI_DIRECTORY]");
        writer.WriteLine("OpenAoW --verify-sdl");
        writer.WriteLine("OpenAoW --fixture NAME --fixtures PATH --out PATH [--game-root PATH]");
        writer.WriteLine("OpenAoW --verify-frame-inputs [--game-root PATH]");
        writer.WriteLine($"Set {ConfiguredPaths.GameRootVariable} when omitting --game-root, and {ConfiguredPaths.FrameFixturesVariable} when omitting --fixtures.");
    }
}
