using Aow.Platform;
using Aow.Platform.Import;
using Aow.Platform.Logging;
using Aow.Platform.Menus;
using Aow.Rtl;
using Aow.Rtl.Host;
using Microsoft.Extensions.Logging;

namespace Aow;

internal static class Program
{
    public static int Main(string[] arguments)
    {
        ProcessSafety.Initialize();
        StartNotice notice = StartNotice.Take(arguments);
        try
        {
            return Run(arguments, notice);
        }
        catch (Exception error)
        {
            // An end before the log is open, or an error while it closes. Run catches every other error.
            notice.Tell(error.ToString());
            return 1;
        }
    }

    private static int Run(string[] arguments, StartNotice notice)
    {
        GameReadFailures.Open();
        DisplayModeRequest requestedMode = DisplayModeRequest.Read(arguments);
        if (requestedMode.Conflict)
        {
            return Refuse(notice, text: "Passing --fullscreen and --windowed together is refused.");
        }

        DisplaySizeRequest requestedSize = DisplaySizeRequest.Read(arguments);
        if (requestedSize.Error is { } sizeError)
        {
            return Refuse(notice, text: sizeError);
        }

        SeatRequest? requestedSeat;
        try
        {
            requestedSeat = SeatRequest.From(Value(arguments, name: SeatRequest.SeatSwitch), directory: Value(arguments, name: SeatRequest.FilesSwitch), waitSeconds: Value(arguments, name: SeatRequest.WaitSwitch), defaultWaitLimit: SeatRequest.DefaultWaitLimit, lastDay: Value(arguments, name: SeatRequest.LastDaySwitch));
        }
        catch (ArgumentException error)
        {
            return Refuse(notice, text: error.Message);
        }

        using ILoggerFactory loggerFactory = HostLogging.Create(LogDirectory(arguments), honorEnvironmentOverrides: !StartNotice.IsToolRun(arguments));
        GlobalExceptionHandlers.Install(loggerFactory);
        RtlHost.LoggerFactory = loggerFactory;
        if (GateSwitches.CultureError("OpenAoW") is { } culture)
        {
            notice.Tell(culture);
            return 1;
        }
        GateSwitches.Enter("Game", arguments);
        StreamWriter? fileLog = null;
        bool starting = !StartNotice.IsToolRun(arguments);
        DesktopStart.Play? start = null;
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

            int scale = requestedSize.Scale(Value(arguments, name: "--scale"));
            int frames = int.Parse(Value(arguments, name: "--frames") ?? "0");
            if (frames < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(frames));
            }

            start = FindGame(arguments, single, frames);
            if (start is null)
            {
                return 0;
            }

            string root = start.Folder;

            // A mode from the command line, the device's included, applies to this run only.
            bool? fullscreen = requestedSize.Fullscreen(requestedMode.Fullscreen);
            using SdlHost host = SdlHost.ForPlayer(root, userDirectory: single ?? Value(arguments, name: "--user-data"), scale, fullscreen: fullscreen, vsync: arguments.Contains("--no-vsync") ? false : null, loggerFactory: loggerFactory, displayModeForced: fullscreen is not null, minimumImage: (requestedSize.MinimumWidth, requestedSize.MinimumHeight), scaleForced: requestedSize.Device is not null || Value(arguments, name: "--scale") is not null, hasPlayer: notice.HasPlayer);
            RtlHost.InstallHost(host);
            using MainForm form = MainForm.Create(host.Display, argument: start.OpenedFile ?? MainForm.FileArgument(arguments), mute: arguments.Contains("--mute"), audioOutput: true, playIntro: true);
            if (OperatingSystem.IsMacOS())
            {
                MacMenuBar.Attach(form, host.Display);
            }

            if (requestedSeat is not null)
            {
                form.WatchSeat(requestedSeat);
            }

            // Create presents the first frame. A game file that did not read is one message, then the title.
            if (ImportScreenText.DesktopDamagedFiles(start) is { } damaged)
            {
                LegacyApplication.ShowMessage(damaged);
            }

            // Create has returned. An error while the program closes is a log line.
            starting = false;

            ImportScreenText.WatchLateFiles(root, offerAgain: start.IsImported);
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
            if (ImportScreenText.DesktopOuterMessage(starting, error: error, start: start) is { } text)
            {
                try
                {
                    notice.Tell(text);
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
            notice.End();
            Game.Saves.FileBoundary.Log = null;
            fileLog?.Dispose();
        }
    }

    // The game files of a run that plays (docs/specs/platform.md section 7). Null means that the player closed the screen that asks for them.
    private static DesktopStart.Play? FindGame(string[] arguments, string? single, int frames)
    {
        bool chooses = arguments.Contains(DesktopGameFiles.ChooseSwitch);
        return single is null
            ? DesktopGameFiles.Find(Value(arguments, name: "--game-root"), chooses: chooses, userDirectory: Value(arguments, name: "--user-data") ?? SdlHost.DefaultUserDirectory(), frameLimit: frames)
            : chooses ? throw new ArgumentException($"Choose one of --single-directory and {DesktopGameFiles.ChooseSwitch}.")
            : new(single, UserDirectory: single, IsImported: false);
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

    // Wrong arguments. The output also gets the list of the right ones.
    private static int Refuse(StartNotice notice, string text)
    {
        notice.Tell(text);
        WriteUsage(Console.Error);
        return 1;
    }

    private static string LogDirectory(string[] arguments)
    {
        try
        {
            string? output = OptionalValue(arguments, name: "--out");
            if (StartNotice.IsToolRun(arguments))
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
        writer.WriteLine($"OpenAoW [FILE] [--game-root PATH | {DesktopGameFiles.ChooseSwitch}] [--user-data PATH | --single-directory PATH] [--scale N] [--fullscreen] [--windowed] [--min-size WIDTHxHEIGHT] [--target-device NAME] [--no-vsync] [--mute] [--smoke-test --fixtures PATH] [--frames N] [--file-log PATH] {SeatRequest.Usage}");
        writer.WriteLine($"Without --game-root the game uses {ConfiguredPaths.GameRootVariable}, then the folder or the file that was chosen before, then an installed copy from GOG or Steam. Without any of them it asks for the game files. {DesktopGameFiles.ChooseSwitch} asks for them again.");
        writer.WriteLine("FILE is a save, which loads at once, or a map, which opens the page that starts a scenario.");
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
        writer.WriteLine($"The tools need {ConfiguredPaths.GameRootVariable} when they get no --game-root, and {ConfiguredPaths.FrameFixturesVariable} when omitting --fixtures.");
    }
}
