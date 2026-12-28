using System.Text.Json;
using System.Text.RegularExpressions;

namespace Obelisk.Cli;

internal static class CatalogPluginInstaller
{
    internal static bool IsReference(string value) =>
        Regex.IsMatch(value, @"\Acommunity-[a-z0-9]+(?:[.-][a-z0-9]+)*@[0-9]+\.[0-9]+\.[0-9]+(?:-[a-zA-Z0-9.-]+)?(?:\+[a-zA-Z0-9.-]+)?\z",
            RegexOptions.CultureInvariant);

    internal static async Task<int> InstallAsync(CliContext context, string reference, CancellationToken cancellation)
    {
        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
        return await InstallAsync(context, reference, client, cancellation).ConfigureAwait(false);
    }

    internal static async Task<int> InstallAsync(CliContext context, string reference, HttpClient client, CancellationToken cancellation)
    {
        var parts = reference["community-".Length..].Split('@');
        var id = parts[0];
        var version = parts[1];
        if (id.Length > 100 || version.Length > 100) throw new ArgumentException("Plugin reference is too long.");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromMinutes(2));
        try
        {
            using var catalog = await client.GetAsync(
                $"https://obeliskengine.duckdns.org/v1/catalog/releases/{id}/{Uri.EscapeDataString(version)}",
                HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            catalog.EnsureSuccessStatusCode();
            using var metadata = new MemoryStream();
            await CopyBoundedAsync(catalog.Content, metadata, 64 * 1024, timeout.Token).ConfigureAwait(false);
            metadata.Position = 0;
            using var json = await JsonDocument.ParseAsync(metadata, cancellationToken: timeout.Token).ConfigureAwait(false);
            var release = json.RootElement;
            if (release.GetProperty("plugin_id").GetString() != id || release.GetProperty("version").GetString() != version ||
                release.GetProperty("status").GetString() != "approved")
                throw new InvalidDataException("The requested release is not approved.");
            if (release.GetProperty("verification").GetProperty("format").GetString() != "zip")
                throw new InvalidDataException("This release uses NuGet. Follow its package reference instructions.");
            var digest = release.GetProperty("artifact_sha256").GetString() ?? "";
            if (!Uri.TryCreate(release.GetProperty("artifact_url").GetString(), UriKind.Absolute, out var uri))
                throw new InvalidDataException("Invalid catalog download URL.");

            using var package = await OpenArtifactAsync(client, uri, timeout.Token).ConfigureAwait(false);
            using var download = new MemoryStream();
            await CopyBoundedAsync(package.Content, download, VerifiedPluginArchive.MaximumBytes, timeout.Token).ConfigureAwait(false);
            download.Position = 0;
            return VerifiedPluginArchive.InstallSnapshot(context, download, digest, version);
        }
        catch (Exception error) when (error is HttpRequestException or JsonException or KeyNotFoundException ||
                                      error is OperationCanceledException && !cancellation.IsCancellationRequested)
        {
            throw new IOException("Unable to retrieve the verified catalog release.", error);
        }
    }

    private static async Task<HttpResponseMessage> OpenArtifactAsync(HttpClient client, Uri uri, CancellationToken token)
    {
        for (var redirects = 0; redirects <= 5; redirects++)
        {
            if (uri.Scheme != Uri.UriSchemeHttps || uri.UserInfo.Length != 0 || uri.IsLoopback)
                throw new InvalidDataException("Artifact downloads require a remote HTTPS URL.");
            var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
            if (response.IsSuccessStatusCode) return response;
            using (response)
            {
                if ((int)response.StatusCode is not (301 or 302 or 303 or 307 or 308) || response.Headers.Location is not { } location)
                    throw new IOException($"Artifact download failed with HTTP {(int)response.StatusCode}.");
                uri = new Uri(uri, location);
            }
        }
        throw new IOException("Too many artifact redirects.");
    }

    private static async Task CopyBoundedAsync(HttpContent content, Stream output, long limit, CancellationToken token)
    {
        if (content.Headers.ContentLength > limit) throw new InvalidDataException("Download exceeds its size limit.");
        await using var input = await content.ReadAsStreamAsync(token).ConfigureAwait(false);
        var buffer = new byte[65536];
        int count;
        while ((count = await input.ReadAsync(buffer, token).ConfigureAwait(false)) != 0)
        {
            if (output.Length + count > limit) throw new InvalidDataException("Download exceeds its size limit.");
            await output.WriteAsync(buffer.AsMemory(0, count), token).ConfigureAwait(false);
        }
    }
}
