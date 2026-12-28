using System.IO.Compression;
using System.Security.Cryptography;

namespace Obelisk.Cli;

internal static class VerifiedPluginArchive
{
    internal static int Install(CliContext context, string path, string sha256)
    {
        const long limit = 256L * 1024 * 1024;
        if (sha256.Length != 64 || !sha256.All(Uri.IsHexDigit))
            throw new ArgumentException("Expected the 64-character SHA-256 from the approved catalog entry.");

        using var file = File.OpenRead(Path.GetFullPath(path, context.WorkingDirectory));
        if (file.Length > limit) throw new InvalidDataException("Plugin archive exceeds 256 MiB.");
        // Hash and extract from the same immutable snapshot.
        using var snapshot = new MemoryStream();
        var buffer = new byte[65536];
        int read;
        while ((read = file.Read(buffer)) != 0)
        {
            if (snapshot.Length + read > limit) throw new InvalidDataException("Plugin archive exceeds 256 MiB.");
            snapshot.Write(buffer, 0, read);
        }
        snapshot.Position = 0;
        if (!string.Equals(Convert.ToHexString(SHA256.HashData(snapshot)), sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Plugin archive SHA-256 does not match the approved digest.");

        snapshot.Position = 0;
        using var archive = new ZipArchive(snapshot, ZipArchiveMode.Read);
        if (archive.Entries.Count > 4096 || archive.Entries.Sum(entry => (decimal)entry.Length) > limit)
            throw new InvalidDataException("Plugin archive exceeds the extraction limits.");
        var staging = Directory.CreateTempSubdirectory("obelisk-verified-");
        try
        {
            archive.ExtractToDirectory(staging.FullName);
            return new PluginCommands().Run(context, "add", staging.FullName);
        }
        finally { staging.Delete(recursive: true); }
    }
}
