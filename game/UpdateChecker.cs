using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Godot;

internal enum UpdateStatus
{
    UpToDate,
    UpdateAvailable,
    Failed
}

internal sealed record UpdateCheckResult(UpdateStatus Status, string LatestTag, string ReleaseUrl);

internal readonly record struct SemVer(int Major, int Minor, int Patch, string Prerelease) : IComparable<SemVer>
{
    public int CompareTo(SemVer other)
    {
        int c = Major.CompareTo(other.Major);
        if (c != 0) return c;
        c = Minor.CompareTo(other.Minor);
        if (c != 0) return c;
        c = Patch.CompareTo(other.Patch);
        if (c != 0) return c;

        bool aPre = !string.IsNullOrEmpty(Prerelease);
        bool bPre = !string.IsNullOrEmpty(other.Prerelease);
        if (!aPre && !bPre) return 0;
        if (!aPre) return 1;  // Stable release > prerelease of same major.minor.patch
        if (!bPre) return -1;

        var aParts = Prerelease.Split('.');
        var bParts = other.Prerelease.Split('.');
        int count = Math.Min(aParts.Length, bParts.Length);
        for (int i = 0; i < count; i++)
        {
            bool aNum = int.TryParse(aParts[i], out int ai);
            bool bNum = int.TryParse(bParts[i], out int bi);
            c = (aNum, bNum) switch
            {
                (true, true) => ai.CompareTo(bi),
                (true, false) => -1,
                (false, true) => 1,
                _ => string.Compare(aParts[i], bParts[i], StringComparison.OrdinalIgnoreCase)
            };
            if (c != 0) return c;
        }
        return aParts.Length.CompareTo(bParts.Length);
    }
}

/// <summary>
/// Strictly manual, opt-in GitHub Releases update checker.
/// Never performs network I/O automatically on startup or screen open; only runs when explicitly triggered by the user.
/// </summary>
internal static class UpdateChecker
{
    internal const string CurrentVersion = "0.4.0";
    internal const string CurrentVersionLabel = "v0.4.0 (Beta)";
    internal const string ReleasesApiUrl = "https://api.github.com/repos/A5Projects/Ambermoon-Godot-Remake/releases?per_page=10";
    internal const string ReleasesPageUrl = "https://github.com/A5Projects/Ambermoon-Godot-Remake/releases";
    private const string AllowedUrlPrefix = "https://github.com/A5Projects/Ambermoon-Godot-Remake/";

    private static readonly Lazy<System.Net.Http.HttpClient> SharedHttp = new(() =>
    {
        var client = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"Ambermoon-Godot-Remake/{CurrentVersion}");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    });

    private static int _checking;

    internal static bool IsChecking => Volatile.Read(ref _checking) != 0;

    /// <summary>Offline test hook replacing the HTTP fetch so automated checks never hit the network.</summary>
    internal static Func<CancellationToken, Task<string>>? TestFetchOverride { get; set; }

    /// <summary>Offline test hook intercepting browser launch calls.</summary>
    internal static Action<string>? TestOpenUrlOverride { get; set; }

    internal static bool TryParseVersion(string? raw, out SemVer version)
    {
        version = default;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        string s = raw.Trim();
        if (s.StartsWith('v') || s.StartsWith('V')) s = s[1..];
        int plus = s.IndexOf('+');
        if (plus >= 0) s = s[..plus];

        string pre = "";
        int dash = s.IndexOf('-');
        if (dash >= 0)
        {
            pre = s[(dash + 1)..].Trim();
            s = s[..dash];
        }

        var parts = s.Split('.');
        if (parts.Length is < 2 or > 3) return false;
        if (!int.TryParse(parts[0], out int major) || major < 0) return false;
        if (!int.TryParse(parts[1], out int minor) || minor < 0) return false;
        int patch = 0;
        if (parts.Length == 3 && (!int.TryParse(parts[2], out patch) || patch < 0)) return false;

        version = new SemVer(major, minor, patch, pre);
        return true;
    }

    internal static UpdateCheckResult ParseReleasesJson(string json, string currentVersion = CurrentVersion)
    {
        if (string.IsNullOrWhiteSpace(json) || !TryParseVersion(currentVersion, out var current))
            return new(UpdateStatus.Failed, "", ReleasesPageUrl);

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
                return new(UpdateStatus.Failed, "", ReleasesPageUrl);

            bool foundAny = false;
            SemVer bestVersion = default;
            string bestTag = "";
            string bestUrl = ReleasesPageUrl;

            foreach (var entry in doc.RootElement.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.Object) continue;
                if (entry.TryGetProperty("draft", out var draftProp) && draftProp.ValueKind == JsonValueKind.True)
                    continue;
                if (!entry.TryGetProperty("tag_name", out var tagProp) || tagProp.ValueKind != JsonValueKind.String)
                    continue;

                string tag = (tagProp.GetString() ?? "").Trim();
                if (!TryParseVersion(tag, out var parsed)) continue;

                if (!foundAny || parsed.CompareTo(bestVersion) > 0)
                {
                    foundAny = true;
                    bestVersion = parsed;
                    bestTag = tag;
                    string? rawUrl = entry.TryGetProperty("html_url", out var urlProp) && urlProp.ValueKind == JsonValueKind.String
                        ? urlProp.GetString()
                        : null;
                    bestUrl = SanitizeReleaseUrl(rawUrl);
                }
            }

            if (!foundAny) return new(UpdateStatus.Failed, "", ReleasesPageUrl);
            var status = bestVersion.CompareTo(current) > 0 ? UpdateStatus.UpdateAvailable : UpdateStatus.UpToDate;
            return new(status, bestTag, bestUrl);
        }
        catch (Exception)
        {
            return new(UpdateStatus.Failed, "", ReleasesPageUrl);
        }
    }

    internal static string SanitizeReleaseUrl(string? url) =>
        !string.IsNullOrWhiteSpace(url) && url.StartsWith(AllowedUrlPrefix, StringComparison.OrdinalIgnoreCase)
            ? url
            : ReleasesPageUrl;

    internal static void OpenReleaseUrl(string? url)
    {
        string safe = SanitizeReleaseUrl(url);
        if (TestOpenUrlOverride != null) TestOpenUrlOverride(safe);
        else OS.ShellOpen(safe);
    }

    internal static void CheckAsync(GodotObject owner, Action<UpdateCheckResult> onCompleted)
    {
        if (!GodotObject.IsInstanceValid(owner)) return;
        if (Interlocked.CompareExchange(ref _checking, 1, 0) != 0) return;

        var fetchOverride = TestFetchOverride;
        _ = Task.Run(async () =>
        {
            UpdateCheckResult result;
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(8));
                string json = fetchOverride != null
                    ? await fetchOverride(cts.Token).ConfigureAwait(false)
                    : await FetchReleasesJsonAsync(cts.Token).ConfigureAwait(false);
                result = ParseReleasesJson(json);
            }
            catch (Exception)
            {
                result = new(UpdateStatus.Failed, "", ReleasesPageUrl);
            }
            finally
            {
                Interlocked.Exchange(ref _checking, 0);
            }

            Callable.From(() =>
            {
                if (GodotObject.IsInstanceValid(owner))
                    onCompleted(result);
            }).CallDeferred();
        });
    }

    private static async Task<string> FetchReleasesJsonAsync(CancellationToken token)
    {
        using var response = await SharedHttp.Value.GetAsync(ReleasesApiUrl, token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
    }
}
