using System.IO.Compression;
using System.Security.Cryptography;

namespace Obelisk.Cli;

internal static class VerifiedPluginArchive
{
    internal const long MaximumBytes = 256L * 1024 * 1024;

    internal static int Install(CliContext context, string path, string sha256)
    {
        using var file = File.OpenRead(Path.GetFullPath(path, context.WorkingDirectory));
        if (file.Length > MaximumBytes) throw new InvalidDataException("Plugin archive exceeds 256 MiB.");
        // Hash and extract from the same immutable snapshot.
        using var snapshot = new MemoryStream();
        var buffer = new byte[65536];
        int read;
        while ((read = file.Read(buffer)) != 0)
        {
            if (snapshot.Length + read > MaximumBytes) throw new InvalidDataException("Plugin archive exceeds 256 MiB.");
            snapshot.Write(buffer, 0, read);
        }
        snapshot.Position = 0;
        return InstallSnapshot(context, snapshot, sha256);
    }

    internal static int InstallSnapshot(CliContext context, Stream snapshot, string sha256, string? version = null)
    {
        if (sha256.Length != 64 || !sha256.All(Uri.IsHexDigit))
            throw new ArgumentException("Expected the 64-character SHA-256 from the approved catalog entry.");

        snapshot.Position = 0;
        if (!string.Equals(Convert.ToHexString(SHA256.HashData(snapshot)), sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Plugin archive SHA-256 does not match the approved digest.");

        snapshot.Position = 0;
        using var archive = new ZipArchive(snapshot, ZipArchiveMode.Read);
        if (archive.Entries.Count > 4096 || archive.Entries.Sum(entry => (decimal)entry.Length) > MaximumBytes)
            throw new InvalidDataException("Plugin archive exceeds the extraction limits.");
        var staging = Directory.CreateTempSubdirectory("obelisk-verified-");
        try
        {
            archive.ExtractToDirectory(staging.FullName);
            if (version != null && Obelisk.Plugin.PluginManifest.Read(
                Path.Combine(staging.FullName, "obelisk.plugin.json")).Version != version)
                throw new InvalidDataException("Plugin manifest version does not match the approved release.");
            return new PluginCommands().Run(context, "add", staging.FullName);
        }
        catch (Obelisk.Plugin.PluginException error) { throw new InvalidDataException(error.Message, error); }
        finally { staging.Delete(recursive: true); }
    }
}
