using PulseJiggler.Core;
using Xunit;

namespace PulseJiggler.Tests;

public class UpdateCheckerTests
{
    [Fact]
    public void TryParseGitHubRepository_ValidatesHostSlugsAndPlaceholders()
    {
        Assert.True(UpdateChecker.TryParseGitHubRepository("https://github.com/devang/pulse-jiggler", out string owner, out string repo));
        Assert.Equal("devang", owner);
        Assert.Equal("pulse-jiggler", repo);

        Assert.True(UpdateChecker.TryParseGitHubRepository("https://github.com/devang/pulse-jiggler.git/", out owner, out repo));
        Assert.Equal("devang", owner);
        Assert.Equal("pulse-jiggler", repo);

        Assert.False(UpdateChecker.TryParseGitHubRepository("https://github.com/<your-github-username>/pulse-jiggler", out _, out _));
        Assert.False(UpdateChecker.TryParseGitHubRepository("http://github.com/devang/pulse-jiggler", out _, out _));
        Assert.False(UpdateChecker.TryParseGitHubRepository("https://example.com/devang/pulse-jiggler", out _, out _));
        Assert.False(UpdateChecker.TryParseGitHubRepository("", out _, out _));
    }

    [Fact]
    public void IsNewerVersion_ComparesSemanticVersionsCorrectly()
    {
        Assert.True(UpdateChecker.IsNewerVersion("1.0.0", "v1.0.1"));
        Assert.True(UpdateChecker.IsNewerVersion("1.0.0", "v2.0.0-beta.1"));
        Assert.False(UpdateChecker.IsNewerVersion("1.0.0", "v1.0.0"));
        Assert.False(UpdateChecker.IsNewerVersion("1.2.0", "v1.1.9"));
        Assert.False(UpdateChecker.IsNewerVersion("1.0.0", "invalid-tag"));
    }

    [Fact]
    public void ParseReleaseJson_DetectsUpdatesAndEnforcesTrustedUrls()
    {
        string availableJson = """
        {
          "tag_name": "v1.1.0",
          "html_url": "https://github.com/devang/pulse-jiggler/releases/tag/v1.1.0",
          "draft": false,
          "prerelease": false
        }
        """;
        var available = UpdateChecker.ParseReleaseJson(availableJson, "1.0.0", "devang", "pulse-jiggler");
        Assert.Equal(UpdateCheckStatus.UpdateAvailable, available.Status);
        Assert.Equal("1.1.0", available.LatestVersion);
        Assert.Equal("v1.1.0", available.ReleaseTag);
        Assert.Equal("https://github.com/devang/pulse-jiggler/releases/tag/v1.1.0", available.ReleaseUrl);

        string untrustedJson = """
        {
          "tag_name": "v1.4.0",
          "html_url": "https://untrusted.example.com/setup.exe",
          "draft": false,
          "prerelease": false
        }
        """;
        var sanitized = UpdateChecker.ParseReleaseJson(untrustedJson, "1.0.0", "devang", "pulse-jiggler");
        Assert.Equal(UpdateCheckStatus.UpdateAvailable, sanitized.Status);
        Assert.Equal("https://github.com/devang/pulse-jiggler/releases/latest", sanitized.ReleaseUrl);
    }

    [Fact]
    public void IsTrustedReleaseUrl_RejectsPrefixConfusionAndUntrustedSchemes()
    {
        Assert.True(UpdateChecker.IsTrustedReleaseUrl("https://github.com/devang/pulse-jiggler/releases", "devang", "pulse-jiggler"));
        Assert.True(UpdateChecker.IsTrustedReleaseUrl("https://github.com/devang/pulse-jiggler/releases/tag/v1.1.0", "devang", "pulse-jiggler"));
        Assert.False(UpdateChecker.IsTrustedReleaseUrl("https://github.com/devang/pulse-jiggler/releasesEvil", "devang", "pulse-jiggler"));
        Assert.False(UpdateChecker.IsTrustedReleaseUrl("http://github.com/devang/pulse-jiggler/releases", "devang", "pulse-jiggler"));
    }
}
