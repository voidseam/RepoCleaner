using RepoCleaner.Repos;

namespace RepoCleaner.Tests;

public class RepoAnalysisTests
{
    [Fact]
    public void Separates_used_and_unused_repos()
    {
        var result = RepoAnalysis.Analyze(
            [new("https://a.com/repo.json", true), new("https://b.com/repo.json", false)],
            [new("Zed", "https://a.com/repo.json"), new("Alpha", "https://a.com/repo.json"), new("Official", "OFFICIAL"), new("Dev", "")]);
        Assert.Equal(["Alpha", "Zed"], result[0].Plugins);
        Assert.Empty(result[1].Plugins);
        Assert.False(result[1].Repo.Enabled);
    }

    [Theory]
    [InlineData("https://A.com/Repo.json")]
    [InlineData("http://a.com/repo.json")]
    [InlineData(" https://a.com/repo.json/ ")]
    public void Almost_equal_addresses_count_as_used(string installedFrom) =>
        Assert.Single(RepoAnalysis.Analyze([new("https://a.com/repo.json", true)], [new("P", installedFrom)])[0].Plugins);

    [Fact]
    public void A_repeated_repo_is_listed_once() =>
        Assert.Single(RepoAnalysis.Analyze([new("https://a.com", true), new("https://a.com", true)], []));

    [Theory]
    [InlineData("https://raw.githubusercontent.com/chirpxiv/PalettePlus/main/repo.json", "chirpxiv / PalettePlus")]
    [InlineData("https://puni.sh/api/repository/veyn", "puni.sh / veyn")]
    [InlineData("https://love.puni.sh/ment.json", "love.puni.sh / ment")]
    [InlineData("https://plugins.aethercast.org/", "plugins.aethercast.org")]
    [InlineData("not a url", "not a url")]
    public void Short_names(string url, string expected) => Assert.Equal(expected, RepoAnalysis.DisplayName(url));
}
