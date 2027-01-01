using System.Text;
using Aow.Platform;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

public sealed class IsolatedGameTestBaseTests(ITestOutputHelper output)
{
    [Fact]
    public async Task AChildWhoseFilterMatchesNoTestFails()
    {
        Probe probe = new(output);
        Exception error = await Assert.ThrowsAnyAsync<Exception>(probe.NoMatchingTest);
        Assert.Contains("returned 0 results", error.Message, comparisonType: StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASkippedChildFailsWithItsReason()
    {
        SkippedProbe probe = new(output);
        Exception error = await Assert.ThrowsAnyAsync<Exception>(probe.SkippedTest);
        Assert.Contains("deliberate skip reason", error.Message, comparisonType: StringComparison.Ordinal);
    }

    [Fact]
    public async Task AMethodWithParametersIsRefusedBeforeAChildStarts()
    {
        Probe probe = new(output);
        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() => probe.ParameterizedTest(1));
        Assert.Contains("has parameters", error.Message, comparisonType: StringComparison.Ordinal);
    }

    private sealed class Probe(ITestOutputHelper output) : IsolatedGameTestBase(output)
    {
        public Task NoMatchingTest() => RunAlone(NoPlay);

        public Task ParameterizedTest(int value)
        {
            _ = value;
            return RunAlone(NoPlay);
        }

        internal static void NoPlay(MainForm form, StringBuilder report)
        {
        }
    }

    public sealed class SkippedProbe(ITestOutputHelper output) : IsolatedGameTestBase(output)
    {
        [Fact(Skip = "deliberate skip reason")]
        public Task SkippedTest() => RunAlone(Probe.NoPlay);
    }
}
