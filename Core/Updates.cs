using System.Security.Cryptography;
using System.Text.Json;

namespace VolumeChanger.Core;

public sealed record UpdateOffer(Version Version, string Hash)
{
    internal string Archive => $"VolumeChanger-{Version}-win-x64.zip";
    internal string Download => $"{Updates.Releases}/download/v{Version}/{Archive}";
}

public sealed class Updates
{
    public const string Releases = "https://github.com/Sklpe/VolumeChanger/releases";
    private const string Latest = "https://api.github.com/repos/Sklpe/VolumeChanger/releases/latest";
    private const string Policy = "https://raw.githubusercontent.com/Sklpe/VolumeChanger/main/update-policy.json";
    private const int MaxArchive = 16 * 1024 * 1024;
    private static readonly HttpClient Client = new(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false
    }) { Timeout = TimeSpan.FromSeconds(45) };

    public static readonly Version Current = Version.Parse(typeof(Updates).Assembly.GetName().Version!.ToString(3));
    private readonly string cache;
    private readonly HttpClient http;
    private Version? minimum;
    public UpdateOffer? Available { get; private set; }
    public bool Required => minimum > Current;
    public TimeSpan NextCheck { get; private set; } = TimeSpan.FromMinutes(10);

    public Updates() : this(Client, Path.Combine(Path.GetDirectoryName(Settings.DefaultPath)!, "minimum-version.txt")) { }

    internal Updates(HttpClient http, string cache)
    {
        this.http = http;
        this.cache = cache;
        try { if (File.Exists(cache)) minimum = ParseVersion(File.ReadAllText(cache)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException) { }
    }

    private static Version ParseVersion(string? text) =>
        Version.TryParse(text, out var version) && version.Build >= 0 && version.Revision < 0 && text == version.ToString()
            ? version : throw new InvalidDataException("Expected a stable version.");

    internal static UpdateOffer ParseRelease(byte[] json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        string? tag = root.GetProperty("tag_name").GetString();
        if (root.GetProperty("draft").GetBoolean() || root.GetProperty("prerelease").GetBoolean()
            || tag is not ['v', ..]) throw new InvalidDataException();
        var version = ParseVersion(tag[1..]);
        var file = new UpdateOffer(version, "");
        foreach (var asset in root.GetProperty("assets").EnumerateArray())
        {
            if (asset.GetProperty("name").GetString() != file.Archive) continue;
            var digest = asset.GetProperty("digest").GetString();
            if (asset.GetProperty("state").GetString() != "uploaded" ||
                asset.GetProperty("size").GetInt64() is <= 0 or > MaxArchive ||
                digest is not { Length: 71 } || !digest.StartsWith("sha256:", StringComparison.Ordinal) ||
                !digest[7..].All(char.IsAsciiHexDigit)) throw new InvalidDataException();
            return file with { Hash = digest[7..] };
        }
        throw new InvalidDataException("Missing Windows package.");
    }

    private static bool Recoverable(Exception ex) => ex is HttpRequestException or OperationCanceledException
        or IOException or InvalidDataException or JsonException or InvalidOperationException or KeyNotFoundException
        or FormatException or UnauthorizedAccessException;

    // Only cache a mandatory floor after a compatible, published release exists.
    // A failed check must neither lock new users out nor erase a confirmed floor.
    public async Task CheckAsync()
    {
        NextCheck = TimeSpan.FromMinutes(10);
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var release = ParseRelease(await ReadAsync(Latest, 1024 * 1024, timeout.Token).ConfigureAwait(false));
            Available = release.Version > Current ? release : null;
            using var doc = JsonDocument.Parse(await ReadAsync(Policy, 4096, timeout.Token).ConfigureAwait(false));
            var floor = ParseVersion(doc.RootElement.GetProperty("minimumVersion").GetString());
            if (floor > release.Version) return;
            NextCheck = Required || floor > Current ? TimeSpan.FromMinutes(10) : TimeSpan.FromHours(6);
            if (floor <= Current)
            {
                minimum = null;
                if (File.Exists(cache)) File.Delete(cache);
            }
            else
            {
                minimum = floor;
                Directory.CreateDirectory(Path.GetDirectoryName(cache)!);
                File.WriteAllText(cache, floor.ToString());
            }
        }
        catch (Exception ex) when (Recoverable(ex)) { }
    }

    private async Task<byte[]> ReadAsync(string url, int limit, CancellationToken token, bool package = false)
    {
        var address = new Uri(url);
        for (int hop = 0; hop <= 3; hop++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, address);
            request.Headers.UserAgent.ParseAdd($"VolumeChanger/{Current}");
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token)
                .ConfigureAwait(false);
            if (package && (int)response.StatusCode is >= 300 and < 400 &&
                response.Headers.Location is { IsAbsoluteUri: true } next && next.Scheme == "https"
                && next.IsDefaultPort && next.UserInfo == "" &&
                next.Host is "release-assets.githubusercontent.com" or "objects.githubusercontent.com" or "github.com")
            {
                address = next;
                continue;
            }
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength > limit) throw new InvalidDataException();
            await response.Content.LoadIntoBufferAsync(limit, token).ConfigureAwait(false);
            return await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false);
        }
        throw new HttpRequestException();
    }

    internal async Task<byte[]> DownloadAsync(UpdateOffer offer)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        var bytes = await ReadAsync(offer.Download, MaxArchive, timeout.Token, true).ConfigureAwait(false);
        if (!Convert.ToHexString(SHA256.HashData(bytes)).Equals(offer.Hash, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Package checksum mismatch.");
        return bytes;
    }

    public async Task<bool> InstallAsync()
    {
        if (Available == null || Available.Version < minimum) await CheckAsync().ConfigureAwait(false);
        var offer = Available;
        if (offer == null || offer.Version <= Current || offer.Version < minimum) return false;
        var archive = await DownloadAsync(offer).ConfigureAwait(false);
        await Task.Run(() => UpdateInstaller.Install(archive, offer.Version)).ConfigureAwait(false);
        return true;
    }
}
