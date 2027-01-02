using Aow.Platform;
using Aow.Platform.Import;

namespace Aow.Game.Tests;

/// <summary>Issue 821. A start that ends before the window of the game says why: in the output when somebody reads it, and else in a box.</summary>
[Collection("Engine")]
[EngineState]
public sealed class StartNoticeTests
{
    /// <summary>The rule for every box of a start.</summary>
    [Theory]
    [InlineData("", false, true, true)]
    [InlineData("--windowed --game-root X", false, true, true)]
    [InlineData("", true, true, false)]
    [InlineData("", false, false, false)]
    [InlineData("--frames 10", false, true, false)]
    [InlineData("--smoke-test", false, true, false)]
    [InlineData("--verify", false, true, false)]
    [InlineData("--verify-sdl", false, true, false)]
    [InlineData("--fixture title-60", false, true, false)]
    [InlineData("--help", false, true, false)]
    public void ABoxShowsToAPlayerWhoHasNoOutput(string arguments, bool hasReader, bool hasDisplay, bool isBox)
    {
        string[] words = arguments.Split(' ', options: StringSplitOptions.RemoveEmptyEntries);
        StartNotice notice = new(words, surroundings: new(HasReader: hasReader, HasDisplay: hasDisplay));
        List<string> boxes = [];
        string output = ErrorOutput(() => notice.Tell("why", showBox: boxes.Add));
        Assert.Equal(isBox ? ["why"] : [], boxes);
        Assert.Equal(isBox ? "" : "why" + Environment.NewLine, output);
        Assert.Equal(words.Length == 0 || words[0] == "--windowed", actual: notice.HasPlayer);
    }

    /// <summary>A box of SDL that does not show leaves the text in the error output, because the system can have no program for messages.</summary>
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void ATextWithoutABoxOfSdlIsInTheOutput(bool isShown, bool isMissing)
    {
        List<string> ofSystem = [];
        string output = ErrorOutput(() => StartNotice.ShowBox("why", tryShow: _ => isMissing ? throw new DllNotFoundException("SDL3") : isShown, showOfSystem: ofSystem.Add));
        Assert.Equal(isShown ? "" : "why" + Environment.NewLine, output);
        Assert.Equal(isShown ? [] : ["why"], ofSystem);
    }

    /// <summary>After a finished game, or after the reason of an early end, an error of the cleaning up has no box.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnErrorAfterTheEndHasNoBox(bool hasReason)
    {
        StartNotice notice = new([], surroundings: new(HasReader: false, HasDisplay: true));
        List<string> boxes = [];
        string output = ErrorOutput(() =>
        {
            if (hasReason)
            {
                notice.Tell("why", showBox: boxes.Add);
            }
            else
            {
                notice.End();
            }

            notice.Tell("The log does not close.", showBox: boxes.Add);
        });
        Assert.Equal(hasReason ? ["why"] : [], boxes);
        Assert.Equal("The log does not close." + Environment.NewLine, output);
    }

    /// <summary>Each early end, in a process with an output that a program reads. Nothing waits for a player.</summary>
    [Theory]
    [InlineData("--fullscreen --windowed", "Passing --fullscreen and --windowed together is refused.")]
    [InlineData("--min-size 1x1", "--min-size")]
    [InlineData("--model-seat 13", "--model-seat takes the number")]
    [InlineData("--single-directory X", "Choose one user data option.")]
    [InlineData("--scale many", "The game did not start.")]
    [InlineData("--game-root <absent>", "The game did not start.")]
    [InlineData("--game-root <absent> --frames 10", "The game did not start.")]
    public async Task AnEarlyEndGivesItsReasonInTheOutput(string arguments, string reason)
    {
        string absent = Path.Combine(Path.GetTempPath(), "openaow-no-such-game");
        (int code, _, string error) = await WindowedFlagTests.Launch(arguments.Replace("<absent>", absent).Split(' '));
        Assert.Equal(1, code);
        Assert.Contains(reason, error, comparisonType: StringComparison.Ordinal);
    }

    /// <summary>Windows 11 24H2 reads the setting from the program file. The rest is the manifest of .NET.</summary>
    [Fact]
    public void TheProgramFileForWindowsOpensNoConsole()
    {
        string manifest = System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(WindowedFlagTests.GameAssembly()));
        Assert.Contains("<consoleAllocationPolicy xmlns=\"http://schemas.microsoft.com/SMI/2024/WindowsSettings\">detached</consoleAllocationPolicy>", manifest, comparisonType: StringComparison.Ordinal);
        Assert.Contains("<requestedExecutionLevel level=\"asInvoker\" uiAccess=\"false\"/>", manifest, comparisonType: StringComparison.Ordinal);
    }

    /// <summary>A library that does not load and a display that SDL does not find have sentences for the player.</summary>
    [Fact]
    public void AMissingPartHasASentence()
    {
        TypeInitializationException error = new("Aow.Probe", innerException: new DllNotFoundException("Unable to load SDL3."));
        Assert.Equal("The game did not start.\n\nA part of OpenAoW is missing or does not fit this computer. Download OpenAoW again.\n\nUnable to load SDL3.", ImportScreenText.DesktopOuterMessage(starting: true, error: error));
        Assert.Null(ImportScreenText.DesktopOuterMessage(starting: false, error: error));
        ArgumentException noDisplay = new("No place.", innerException: new InvalidOperationException("SDL: No available video device"));
        Assert.Equal("The game did not start.\n\nNo place.\n\nSDL: No available video device", ImportScreenText.DesktopOuterMessage(starting: true, error: noDisplay));
    }

    private static string ErrorOutput(Action action)
    {
        TextWriter error = Console.Error;
        using StringWriter output = new();
        Console.SetError(output);
        try
        {
            action();
        }
        finally
        {
            Console.SetError(error);
        }

        return output.ToString();
    }
}
