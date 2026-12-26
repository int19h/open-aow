namespace Aow.Game.Tests;

/// <summary>Issue 724. The current text still names a nullable rule and two files that are gone.</summary>
public sealed class DocsCurrentNamesTests
{
    [Fact]
    public void TheDocsNameTheFilesAndTheNullableRuleThatExist()
    {
        string root = TestData.RepositoryRoot ?? throw new DirectoryNotFoundException(TestData.MissingRootMessage);
        string process = File.ReadAllText(Path.Combine(root, "docs", "process.md"));
        string design = File.ReadAllText(Path.Combine(root, "docs", "design.md"));
        Assert.DoesNotContain("carries a file-level `#nullable disable`", process, comparisonType: StringComparison.Ordinal);
        Assert.DoesNotContain("AoWE.ProductionOrders.cs", design, comparisonType: StringComparison.Ordinal);
        Assert.DoesNotContain("AoWE.DiplomaticProposals.cs", design, comparisonType: StringComparison.Ordinal);
        Assert.Contains("World/Structures/ProductionOrder.cs", design, comparisonType: StringComparison.Ordinal);
        Assert.Contains("Session/DiplomaticProposal.cs", design, comparisonType: StringComparison.Ordinal);
    }
}
