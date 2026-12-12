using System;
using System.Formats.Tar;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using SharpCompressException = SharpCompress.Common.SharpCompressException;
using SharpCompress.Compressors.BZip2;
using SkyCD.Plugin.Ai.Description.Exceptions;
using SkyCD.SDK.Capabilities.Networking;

namespace SkyCD.Plugin.Ai.Description.Sources;

internal static class AgentExecutableArchive
{
    private const long MaxAgentBytes = 1024L * 1024 * 1024;

    internal static async Task<string> DownloadAsync(IHttpClient httpClient, Uri uri, string? checksum, string command,
        string directory, CancellationToken cancellationToken)
    {
        var archive = Path.Combine(directory, ".download");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(5));
        using (var request = new HttpRequestMessage(HttpMethod.Get, uri))
        using (var response = await httpClient.SendAsync(request, timeout.Token))
        {
            response.EnsureSuccessStatusCode();
            await using var source = await response.Content.ReadAsStreamAsync(timeout.Token);
            await using var destination = File.Create(archive);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[65536];
            int count;
            while ((count = await source.ReadAsync(buffer, timeout.Token)) > 0)
            {
                if (destination.Length + count > MaxAgentBytes)
                    throw new AgentDownloadTooLargeException();
                hash.AppendData(buffer, 0, count);
                await destination.WriteAsync(buffer.AsMemory(0, count), timeout.Token);
            }

            if (checksum is not null &&
                !string.Equals(Convert.ToHexString(hash.GetHashAndReset()), checksum, StringComparison.OrdinalIgnoreCase))
                throw new AgentChecksumMismatchException();
        }

        var payload = Path.Combine(directory, "payload");
        Directory.CreateDirectory(payload);
        var expectedPath = AgentInstallationDirectory.SafeChildPath(payload, command);
        try
        {
            await Task.Run(() => ExtractAgent(archive, payload, expectedPath, timeout.Token), timeout.Token);
        }
        catch (SharpCompressException exception)
        {
            throw new InvalidDataException("The bzip2 agent archive could not be decoded.", exception);
        }
        File.Delete(archive);
        if (!File.Exists(expectedPath))
            throw new MissingAgentArchiveBinaryException(command);
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(expectedPath, File.GetUnixFileMode(expectedPath) | UnixFileMode.UserExecute);
        return expectedPath;
    }

    private static void ExtractAgent(string archive, string destination, string executable, CancellationToken cancellationToken)
    {
        using var source = File.OpenRead(archive);
        Span<byte> signature = stackalloc byte[4];
        var bytes = source.ReadAtLeast(signature, signature.Length, throwOnEndOfStream: false);
        source.Position = 0;
        long total = 0;
        var entries = 0;
        void CheckEntry(long length)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (++entries > 15000 || length > MaxAgentBytes - total)
                throw new ExtractedAgentSizeLimitExceededException();
            total += length;
        }

        var isGzip = bytes >= 2 && signature[0] == 31 && signature[1] == 139;
        var isBzip2 = bytes == 4 && signature[0] == 'B' && signature[1] == 'Z' &&
            signature[2] == 'h' && signature[3] is >= (byte)'1' and <= (byte)'9';

        if (bytes == 4 && signature[0] == 'P' && signature[1] == 'K')
        {
            using var zip = new ZipArchive(source, ZipArchiveMode.Read);
            foreach (var entry in zip.Entries)
            {
                CheckEntry(entry.Length);
                if (entry.FullName is "./" or ".\\") continue;
                var path = AgentInstallationDirectory.SafeChildPath(destination, entry.FullName);
                if (entry.Name.Length == 0) Directory.CreateDirectory(path);
                else
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    using var input = entry.Open();
                    using var output = File.Open(path, FileMode.CreateNew);
                    var buffer = new byte[65536];
                    long written = 0;
                    int count;
                    while ((count = input.Read(buffer)) > 0)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        if (written + count > entry.Length)
                            throw new ArchiveEntrySizeMismatchException();
                        output.Write(buffer, 0, count);
                        written += count;
                    }
                    SetArchiveMode(path, (entry.ExternalAttributes >> 16) & 511);
                }
            }
        }
        else if (isGzip || isBzip2)
        {
            using Stream decompressed = isGzip
                ? new GZipStream(source, CompressionMode.Decompress)
                : BZip2Stream.Create(source, SharpCompress.Compressors.CompressionMode.Decompress, decompressConcatenated: true);
            using var tar = new TarReader(decompressed);
            while (tar.GetNextEntry() is { } entry)
            {
                CheckEntry(entry.Length);
                if (entry.EntryType == TarEntryType.Directory) continue;
                if (entry.EntryType is not (TarEntryType.RegularFile or TarEntryType.V7RegularFile))
                    throw new UnsupportedArchiveEntryTypeException();
                var path = AgentInstallationDirectory.SafeChildPath(destination, entry.Name);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                using var output = File.Open(path, FileMode.CreateNew);
                entry.DataStream?.CopyTo(output);
                SetArchiveMode(path, (int)entry.Mode);
            }
        }
        else
        {
            // The registry also supports direct Windows, ELF and Mach-O binaries.
            var magic = bytes == 4 ? Convert.ToHexString(signature) : string.Empty;
            if (!magic.StartsWith("4D5A", StringComparison.Ordinal) && magic is not
                ("7F454C46" or "FEEDFACE" or "CEFAEDFE" or "FEEDFACF" or "CFFAEDFE" or "CAFEBABE" or "CAFEBABF"))
                throw new UnsupportedAgentArchiveFormatException();
            Directory.CreateDirectory(Path.GetDirectoryName(executable)!);
            using var output = File.Open(executable, FileMode.CreateNew);
            source.CopyTo(output);
        }
    }

    private static void SetArchiveMode(string path, int mode)
    {
        if (!OperatingSystem.IsWindows() && (mode & 73) != 0)
            File.SetUnixFileMode(path, File.GetUnixFileMode(path) | UnixFileMode.UserExecute);
    }
}
