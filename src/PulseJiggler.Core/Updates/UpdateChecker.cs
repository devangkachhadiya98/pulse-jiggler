using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;

namespace PulseJiggler.Core;

public enum UpdateCheckStatus
{
    UpToDate,
    UpdateAvailable,
    NotConfigured,
    Failed
}

public sealed record UpdateCheckResult
{
    public UpdateCheckStatus Status
    {
        get; init;
    }
    public string CurrentVersion { get; init; } = "1.0.0";
    public string LatestVersion { get; init; } = "";
    public string ReleaseTag { get; init; } = "";
    public string ReleaseUrl { get; init; } = "";
    public string Message { get; init; } = "";
}

/// <summary>
/// Opt-in, read-only GitHub Releases update checker with strict repository and release-URL validation.
/// </summary>
public static class UpdateChecker
{
    private static readonly HttpClient Client = CreateClient();

    private static HttpClient CreateClient()
    {
        var http = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(8)
        };
        http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return http;
    }

    public static string GetCurrentVersion(Assembly? assembly)
    {
        if (assembly == null)
        {
            return "1.0.0";
        }

        var info = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>();
        if (info != null && !string.IsNullOrWhiteSpace(info.InformationalVersion))
        {
            string raw = info.InformationalVersion.Trim();
            int plus = raw.IndexOf('+');
            return plus > 0 ? raw[..plus] : raw;
        }

        Version? version = assembly.GetName().Version;
        return version == null ? "1.0.0" : version.ToString(3);
    }

    public static string GetRepositoryUrl(Assembly? assembly)
    {
        if (assembly == null)
        {
            return "";
        }

        foreach (var item in assembly.GetCustomAttributes<AssemblyMetadataAttribute>())
        {
            if (string.Equals(item.Key, "RepositoryUrl", StringComparison.OrdinalIgnoreCase) && item.Value != null)
            {
                return item.Value.Trim();
            }
        }

        return "";
    }

    public static bool TryParseGitHubRepository(string? repositoryUrl, out string owner, out string repo)
    {
        owner = "";
        repo = "";
        if (string.IsNullOrWhiteSpace(repositoryUrl))
        {
            return false;
        }

        string trimmed = repositoryUrl.Trim();
        if (trimmed.Contains('<') || trimmed.Contains('>'))
        {
            return false;
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? uri) ||
            !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string[] segments = uri.AbsolutePath.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length != 2)
        {
            return false;
        }

        string rawOwner = segments[0];
        string rawRepo = segments[1].EndsWith(".git", StringComparison.OrdinalIgnoreCase)
            ? segments[1][..^4]
            : segments[1];

        if (!IsValidSlug(rawOwner) || !IsValidSlug(rawRepo))
        {
            return false;
        }

        owner = rawOwner;
        repo = rawRepo;
        return true;
    }

    private static bool IsValidSlug(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        foreach (char ch in value)
        {
            bool allowed = (ch >= 'A' && ch <= 'Z') ||
                           (ch >= 'a' && ch <= 'z') ||
                           (ch >= '0' && ch <= '9') ||
                           ch is '.' or '_' or '-';
            if (!allowed)
            {
                return false;
            }
        }

        return true;
    }

    public static bool TryParseVersion(string? text, out Version? version)
    {
        version = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string clean = text.Trim();
        if (clean[0] is 'v' or 'V')
        {
            clean = clean[1..];
        }

        int suffix = clean.IndexOfAny(['-', '+']);
        if (suffix >= 0)
        {
            clean = clean[..suffix];
        }

        if (!Version.TryParse(clean, out Version? parsed))
        {
            return false;
        }

        version = new Version(
            Math.Max(0, parsed.Major),
            Math.Max(0, parsed.Minor),
            Math.Max(0, parsed.Build));
        return true;
    }

    public static bool IsNewerVersion(string currentVersion, string latestTag)
    {
        if (!TryParseVersion(currentVersion, out Version? current) ||
            !TryParseVersion(latestTag, out Version? latest) ||
            current == null ||
            latest == null)
        {
            return false;
        }

        return latest > current;
    }

    public static bool IsTrustedReleaseUrl(string? url, string expectedOwner, string expectedRepo)
    {
        if (string.IsNullOrWhiteSpace(url) ||
            string.IsNullOrWhiteSpace(expectedOwner) ||
            string.IsNullOrWhiteSpace(expectedRepo))
        {
            return false;
        }

        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out Uri? uri) ||
            !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string expectedPrefix = $"/{expectedOwner}/{expectedRepo}/releases";
        return uri.AbsolutePath.Equals(expectedPrefix, StringComparison.OrdinalIgnoreCase) ||
               uri.AbsolutePath.StartsWith(expectedPrefix + "/", StringComparison.OrdinalIgnoreCase);
    }

    public static UpdateCheckResult ParseReleaseJson(string json, string currentVersion, string owner, string repo)
    {
        string fallbackUrl = $"https://github.com/{owner}/{repo}/releases/latest";
        if (string.IsNullOrWhiteSpace(json))
        {
            return new UpdateCheckResult
            {
                Status = UpdateCheckStatus.Failed,
                CurrentVersion = currentVersion,
                ReleaseUrl = fallbackUrl,
                Message = "Could not check for updates (empty response)."
            };
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return new UpdateCheckResult
                {
                    Status = UpdateCheckStatus.Failed,
                    CurrentVersion = currentVersion,
                    ReleaseUrl = fallbackUrl,
                    Message = "Could not check for updates (unexpected response)."
                };
            }

            bool isDraft = root.TryGetProperty("draft", out JsonElement draftProp) && draftProp.ValueKind == JsonValueKind.True;
            bool isPrerelease = root.TryGetProperty("prerelease", out JsonElement preProp) && preProp.ValueKind == JsonValueKind.True;
            if (isDraft || isPrerelease)
            {
                return new UpdateCheckResult
                {
                    Status = UpdateCheckStatus.UpToDate,
                    CurrentVersion = currentVersion,
                    LatestVersion = currentVersion,
                    ReleaseUrl = fallbackUrl,
                    Message = $"You are up to date (v{currentVersion})."
                };
            }

            string tag = root.TryGetProperty("tag_name", out JsonElement tagProp) && tagProp.ValueKind == JsonValueKind.String
                ? (tagProp.GetString() ?? "").Trim()
                : "";
            string htmlUrl = root.TryGetProperty("html_url", out JsonElement urlProp) && urlProp.ValueKind == JsonValueKind.String
                ? urlProp.GetString() ?? ""
                : "";

            string trustedUrl = IsTrustedReleaseUrl(htmlUrl, owner, repo) ? htmlUrl.Trim() : fallbackUrl;
            string normalizedLatest = TryParseVersion(tag, out Version? parsedLatest) && parsedLatest != null
                ? parsedLatest.ToString(3)
                : "";

            if (IsNewerVersion(currentVersion, tag))
            {
                return new UpdateCheckResult
                {
                    Status = UpdateCheckStatus.UpdateAvailable,
                    CurrentVersion = currentVersion,
                    LatestVersion = normalizedLatest,
                    ReleaseTag = tag,
                    ReleaseUrl = trustedUrl,
                    Message = $"Update available: {tag}"
                };
            }

            return new UpdateCheckResult
            {
                Status = UpdateCheckStatus.UpToDate,
                CurrentVersion = currentVersion,
                LatestVersion = string.IsNullOrEmpty(normalizedLatest) ? currentVersion : normalizedLatest,
                ReleaseTag = tag,
                ReleaseUrl = trustedUrl,
                Message = $"You are up to date (v{currentVersion})."
            };
        }
        catch (JsonException)
        {
            return new UpdateCheckResult
            {
                Status = UpdateCheckStatus.Failed,
                CurrentVersion = currentVersion,
                ReleaseUrl = fallbackUrl,
                Message = "Could not check for updates (invalid response format)."
            };
        }
    }

    public static async Task<UpdateCheckResult> CheckLatestAsync(
        string currentVersion,
        string repositoryUrl,
        CancellationToken cancellationToken = default)
    {
        string normalizedCurrent = string.IsNullOrWhiteSpace(currentVersion) ? "1.0.0" : currentVersion.Trim();
        if (!TryParseGitHubRepository(repositoryUrl, out string owner, out string repo))
        {
            return new UpdateCheckResult
            {
                Status = UpdateCheckStatus.NotConfigured,
                CurrentVersion = normalizedCurrent,
                Message = "Update feed is not configured in this local build."
            };
        }

        string apiUrl = $"https://api.github.com/repos/{owner}/{repo}/releases/latest";
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, apiUrl);
            request.Headers.UserAgent.Clear();
            request.Headers.UserAgent.Add(new ProductInfoHeaderValue("PulseJiggler", normalizedCurrent));
            using HttpResponseMessage response = await Client.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return new UpdateCheckResult
                {
                    Status = UpdateCheckStatus.UpToDate,
                    CurrentVersion = normalizedCurrent,
                    LatestVersion = normalizedCurrent,
                    ReleaseUrl = $"https://github.com/{owner}/{repo}/releases",
                    Message = $"No published releases found yet (v{normalizedCurrent})."
                };
            }

            if (!response.IsSuccessStatusCode)
            {
                return new UpdateCheckResult
                {
                    Status = UpdateCheckStatus.Failed,
                    CurrentVersion = normalizedCurrent,
                    Message = $"Could not check for updates (HTTP {(int)response.StatusCode})."
                };
            }

            string json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return ParseReleaseJson(json, normalizedCurrent, owner, repo);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return new UpdateCheckResult
            {
                Status = UpdateCheckStatus.Failed,
                CurrentVersion = normalizedCurrent,
                Message = "Could not check for updates (offline or unreachable)."
            };
        }
    }
}
