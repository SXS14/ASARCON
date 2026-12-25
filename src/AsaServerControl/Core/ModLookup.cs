using System.IO;
using System.Net.Http;
using System.Text.Json;

namespace AsaServerControl.Core;
public static class ModLookup
{
    // Disable redirects so the API key cannot be forwarded to a different host.
    private static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false })
    { Timeout = TimeSpan.FromSeconds(15) };
    public static async Task<ModEntry> ResolveAsync(string id, string key, CancellationToken ct)
    {
        id = AsaRules.ParseIds(id).Single();
        using var request = new HttpRequestMessage(HttpMethod.Get, $"https://api.curseforge.com/v1/mods/{id}");
        request.Headers.Add("x-api-key", key);
        using var reply = await Client.SendAsync(request, ct);
        if (!reply.IsSuccessStatusCode) throw new HttpRequestException($"CurseForge returned HTTP {(int)reply.StatusCode} for mod {id}.");
        using var document = JsonDocument.Parse(await reply.Content.ReadAsStringAsync(ct));
        var data = document.RootElement.GetProperty("data");
        if (data.GetProperty("id").GetInt32().ToString() != id) throw new IOException("Unexpected CurseForge project ID.");
        string name = data.GetProperty("name").GetString() ?? "";
        string url = "";
        if (data.TryGetProperty("links", out var links) && links.TryGetProperty("websiteUrl", out var site))
            url = site.GetString() ?? "";
        // The URL also identifies the game. Refuse to label projects from other games as ASA.
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps ||
            !(uri.Host.Equals("www.curseforge.com", StringComparison.OrdinalIgnoreCase) ||
              uri.Host.Equals("curseforge.com", StringComparison.OrdinalIgnoreCase)) ||
            !uri.AbsolutePath.StartsWith("/ark-survival-ascended/", StringComparison.OrdinalIgnoreCase))
            throw new IOException($"Project {id} was not verified as an ASA mod.");
        return new ModEntry(id, name, url);
    }
}
