using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using VolumeChanger.Core;

namespace VolumeChanger.Tests;

internal static partial class Program
{
    private sealed class ReleaseFeed : HttpMessageHandler
    {
        public string Latest = "99.0.0", Floor = "0.0.0";
        public bool Offline, Tamper, Redirect;
        public byte[] Contents = [11, 12, 13];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            if (Offline) throw new HttpRequestException();
            var response = new HttpResponseMessage(HttpStatusCode.OK);
            var uri = request.RequestUri!;
            response.Content = uri.Host switch
            {
                "api.github.com" => new StringContent(JsonSerializer.Serialize(new
                {
                    tag_name = "v" + Latest, draft = false, prerelease = false,
                    assets = new[] { new
                    {
                        name = $"VolumeChanger-{Latest}-win-x64.zip", size = Contents.Length, state = "uploaded",
                        digest = "sha256:" + Convert.ToHexString(SHA256.HashData(Contents))
                    } }
                })),
                "raw.githubusercontent.com" => new StringContent(JsonSerializer.Serialize(new { minimumVersion = Floor })),
                "github.com" => new ByteArrayContent(Tamper ? [3, 2, 1] : Contents),
                _ => throw new Exception("Unexpected host.")
            };
            if (Redirect && uri.Host == "github.com")
            {
                response.StatusCode = HttpStatusCode.Found;
                response.Headers.Location = new Uri("https://example.org/file.zip");
            }
            return Task.FromResult(response);
        }
    }

    private static async Task CheckUpdates()
    {
        string folder = Directory.CreateTempSubdirectory("vc-update-").FullName;
        string cache = Path.Combine(folder, "minimum.txt");
        var feed = new ReleaseFeed();
        using var http = new HttpClient(feed);
        try
        {
            var service = new Updates(http, cache);
            await service.CheckAsync();
            var offer = service.Available!;
            Check(offer.Version == new Version(99, 0, 0) && !service.Required, "optional stable release");
            Check((await service.DownloadAsync(offer)).SequenceEqual(feed.Contents), "verified ZIP download");
            feed.Tamper = true;
            try { await service.DownloadAsync(offer); throw new Exception("Accepted altered package."); }
            catch (InvalidDataException) { Check(true, "reject a changed ZIP"); }
            feed.Tamper = false;
            feed.Redirect = true;
            try { await service.DownloadAsync(offer); throw new Exception("Followed foreign redirect."); }
            catch (HttpRequestException) { Check(true, "reject a foreign download host"); }
            feed.Redirect = false;
            feed.Floor = "100.0.0";
            await service.CheckAsync();
            Check(!service.Required && !File.Exists(cache), "unpublished minimum cannot block the mixer");
            feed.Floor = feed.Latest;
            await service.CheckAsync();
            Check(service.Required, "enforce a published minimum");
            feed.Offline = true;
            var cached = new Updates(http, cache);
            await cached.CheckAsync();
            Check(cached.Required, "confirmed minimum survives restart offline");
            var fresh = new Updates(http, Path.Combine(folder, "other.txt"));
            await fresh.CheckAsync();
            Check(!fresh.Required && fresh.Available == null, "offline first run stays usable");
            feed.Offline = false;
            feed.Floor = "0.0.0";
            await cached.CheckAsync();
            Check(!cached.Required && !File.Exists(cache), "lowering minimum unlocks the mixer");
            foreach (var tag in new[] { Updates.Current.ToString(), "1.0.0", "99.0.0-beta" })
            {
                feed.Latest = tag;
                await cached.CheckAsync();
                Check(cached.Available == null, $"skip {tag}");
            }
            string stage = Directory.CreateDirectory(Path.Combine(folder, "stage")).FullName;
            string[] names = ["VolumeChanger.exe", "VolumeChanger.CMD.exe"];
            foreach (var name in names)
            {
                File.WriteAllText(Path.Combine(folder, name), "previous");
                File.WriteAllText(Path.Combine(stage, name), "new");
            }
            File.WriteAllText(Path.Combine(folder, "settings.json"), "unchanged");
            try { UpdateInstaller.Swap(folder, stage, names, () => throw new IOException("Startup failed")); }
            catch (IOException) { }
            Check(names.All(n => File.ReadAllText(Path.Combine(folder, n)) == "previous"), "rollback both files on launch failure");
            UpdateInstaller.Swap(folder, stage, names, () => { });
            Check(names.All(n => File.ReadAllText(Path.Combine(folder, n)) == "new") &&
                File.ReadAllText(Path.Combine(folder, "settings.json")) == "unchanged", "replace both programs and preserve user files");
        }
        finally { Directory.Delete(folder, recursive: true); }
    }
}
