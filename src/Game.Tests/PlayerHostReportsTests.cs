namespace Aow.Game.Tests;

/// <summary>
/// Issue 720. One drawing or input error on iOS ends the game, because that player host never
/// turns error reports on. The desktop, Android and iOS entries share one host that does.
/// </summary>
public sealed class PlayerHostReportsTests
{
    [Fact]
    public void ThePlayerEntriesShareOneHostThatReportsErrors()
    {
        string ios = Read("src", "Ios", "Program.cs");
        Assert.True(
            ios.Contains("reportInputExceptions: true", comparisonType: StringComparison.Ordinal) || ios.Contains("SdlHost.ForPlayer(", comparisonType: StringComparison.Ordinal),
            userMessage: "The iOS player host does not turn on error reports.");

        Share(ios);
        Share(Read("src", "Android", "GameStart.cs"));
        Share(Read("src", "Aow", "Program.cs"));
        Assert.DoesNotContain("SdlHost.ForPlayer(", Read("src", "Headless", "HeadlessHost.cs"), comparisonType: StringComparison.Ordinal);
    }

    private static void Share(string source)
    {
        Assert.Contains("SdlHost.ForPlayer(", source, comparisonType: StringComparison.Ordinal);
        Assert.DoesNotContain("reportInputExceptions", source, comparisonType: StringComparison.Ordinal);
    }

    private static string Read(params string[] parts)
    {
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !(File.Exists(Path.Combine(root.FullName, "Directory.Build.props")) && Directory.Exists(Path.Combine(root.FullName, "src"))))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        string path = root.FullName;
        foreach (string part in parts)
        {
            path = Path.Combine(path, part);
        }

        return File.ReadAllText(path);
    }
}
