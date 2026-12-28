using System.IO.Compression;
using System.Security.Cryptography;
using System.Net;
using System.Text.Json;
using Obelisk.Cli;
using Xunit;

public sealed class CatalogInstallTests
{
    [Theory]
    [InlineData("withdrawn", false)]
    [InlineData("approved", true)]
    public async Task RejectsWithdrawnOrMismatchedZip(string status, bool downloads)
    {
        var requests = 0;
        using var http = new HttpClient(new Handler(request =>
        {
            requests++;
            if (requests == 2)
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([1, 2]) };
            Assert.EndsWith("/v1/catalog/releases/example/1.2.0", request.RequestUri!.AbsolutePath);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(new
                {
                    plugin_id = "example", version = "1.2.0", status,
                    verification = new { format = "zip" },
                    artifact_url = "https://packages.example/example.zip",
                    artifact_sha256 = new string('0', 64)
                }))
            };
        }));
        var context = new CliContext(Path.GetTempPath(), TextWriter.Null, TextWriter.Null);
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            CatalogPluginInstaller.InstallAsync(context, "community-example@1.2.0", http, default));
        Assert.Equal(downloads ? 2 : 1, requests);
    }

    [Fact]
    public async Task InstallsApprovedZipIntoProject()
    {
        using var zip = new MemoryStream();
        using (var archive = new ZipArchive(zip, ZipArchiveMode.Create, leaveOpen: true))
        {
            using (var writer = new StreamWriter(archive.CreateEntry("obelisk.plugin.json").Open()))
                writer.Write("""{"schemaVersion":1,"name":"example","version":"1.2.0","engineMinimum":"1.0.0","engineMaximumExclusive":"1.1.0","assembly":"Example.dll","entryPoint":"Example.Plugin"}""");
            using var dll = archive.CreateEntry("Example.dll").Open();
            dll.WriteByte(0);
        }
        var bytes = zip.ToArray();
        using var http = new HttpClient(new Handler(request => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = request.RequestUri!.Host == "packages.example"
                ? new ByteArrayContent(bytes)
                : new StringContent(JsonSerializer.Serialize(new
                {
                    plugin_id = "example", version = "1.2.0", status = "approved",
                    verification = new { format = "zip" },
                    artifact_url = "https://packages.example/example.zip",
                    artifact_sha256 = Convert.ToHexString(SHA256.HashData(bytes))
                }))
        }));
        var root = Directory.CreateTempSubdirectory("obelisk-catalog-test-");
        try
        {
            var context = new CliContext(root.FullName, TextWriter.Null, TextWriter.Null);
            Assert.Equal(0, CliApplication.Run(["new", "Game"], context));
            var game = Path.Combine(root.FullName, "Game");
            Assert.Equal(0, await CatalogPluginInstaller.InstallAsync(context with { WorkingDirectory = game },
                "community-example@1.2.0", http, default));
            Assert.True(File.Exists(Path.Combine(game, "plugins", "example", "Example.dll")));
        }
        finally { root.Delete(recursive: true); }
    }

    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            Task.FromResult(respond(request));
    }
}
