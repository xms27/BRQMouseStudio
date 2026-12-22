using System.Net.Http.Headers;
using System.Text.Json;

namespace BRQFileSentinel.Infrastructure;

public sealed record UpdateInfo(string Tag, string Url, string Notes);

public sealed class UpdateChecker
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };
    private const string Releases = "https://api.github.com/repos/xms27/BRQMouseStudio/releases?per_page=30";
    public async Task<UpdateInfo?> CheckAsync(CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Releases);
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("BRQ-File-Sentinel", "0.1.0"));
        using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Array) return null;
        var current = typeof(UpdateChecker).Assembly.GetName().Version ?? new Version(0, 0, 0);
        UpdateInfo? latest = null;
        Version? latestVersion = null;
        foreach (var release in root.EnumerateArray())
        {
            if (release.TryGetProperty("draft", out var draft) && draft.GetBoolean()) continue;
            if (release.TryGetProperty("prerelease", out var prerelease) && prerelease.GetBoolean()) continue;
            string tag = release.GetProperty("tag_name").GetString() ?? "";
            if (!tag.StartsWith("filesentinel-v", StringComparison.OrdinalIgnoreCase)) continue;
            if (!Version.TryParse(tag["filesentinel-v".Length..], out var version) || version <= current || (latestVersion is not null && version <= latestVersion)) continue;
            string url = release.GetProperty("html_url").GetString() ?? "";
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || uri.Host != "github.com") continue;
            string notes = release.TryGetProperty("body", out var body) ? body.GetString() ?? "" : "";
            latest = new(tag, uri.ToString(), notes);
            latestVersion = version;
        }
        return latest;
    }
}
