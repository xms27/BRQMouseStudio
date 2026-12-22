using System.Security.Cryptography;
using System.Text;

namespace BRQFileSentinel.Core;

/// <summary>Computes hashes and reports a small, explicit set of static indicators. Never executes input files.</summary>
public sealed class StaticScanner(int maximumMegabytes = 200)
{
    private static readonly byte[] Eicar = Encoding.ASCII.GetBytes("X5O!P%@AP[4\\PZX54(P^)7CC)7}$EICAR-STANDARD-ANTIVIRUS-TEST-FILE!$H+H*");
    private static readonly HashSet<string> ExecutableExtensions = new(StringComparer.OrdinalIgnoreCase) { ".exe", ".dll", ".scr", ".com", ".msi", ".bat", ".cmd", ".ps1", ".vbs", ".js" };
    private static readonly Dictionary<string, byte[]> Headers = new(StringComparer.OrdinalIgnoreCase)
    {
        [".exe"] = [0x4D, 0x5A], [".dll"] = [0x4D, 0x5A], [".pdf"] = [0x25, 0x50, 0x44, 0x46],
        [".png"] = [0x89, 0x50, 0x4E, 0x47], [".jpg"] = [0xFF, 0xD8, 0xFF], [".jpeg"] = [0xFF, 0xD8, 0xFF],
        [".zip"] = [0x50, 0x4B, 0x03, 0x04], [".docx"] = [0x50, 0x4B, 0x03, 0x04], [".xlsx"] = [0x50, 0x4B, 0x03, 0x04]
    };

    public async Task<ScanResult> ScanAsync(string path, CancellationToken ct = default)
    {
        var info = new FileInfo(path);
        if (!info.Exists) throw new FileNotFoundException("File no longer exists.");
        if ((info.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Reparse-point files are skipped for safety.");
        long maxBytes = Math.Max(1, maximumMegabytes) * 1024L * 1024L;
        if (info.Length > maxBytes) return new(path, info.Length, "", DateTimeOffset.UtcNow, Array.Empty<Finding>(), "Skipped: file exceeds configured size limit.");

        long initialLength = info.Length;
        DateTime initialWrite = info.LastWriteTimeUtc;
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] buffer = new byte[64 * 1024];
        byte[] head = new byte[16]; int headCount = 0;
        var ring = new byte[Eicar.Length]; int ringCount = 0, ringPos = 0;
        bool eicar = false;
        while (true)
        {
            int read = await stream.ReadAsync(buffer, ct);
            if (read == 0) break;
            sha.AppendData(buffer, 0, read);
            for (int i = 0; i < read && headCount < head.Length; i++) head[headCount++] = buffer[i];
            for (int i = 0; i < read; i++)
            {
                ring[ringPos] = buffer[i]; ringPos = (ringPos + 1) % ring.Length; if (ringCount < ring.Length) ringCount++;
                if (ringCount == ring.Length && ring[ringPos] == Eicar[0])
                {
                    bool matched = true;
                    for (int j = 0; j < Eicar.Length; j++) if (ring[(ringPos + j) % ring.Length] != Eicar[j]) { matched = false; break; }
                    if (matched) eicar = true;
                }
            }
        }
        var after = new FileInfo(path);
        if (after.Exists && (after.Length != initialLength || after.LastWriteTimeUtc != initialWrite))
            return new(path, initialLength, Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant(), DateTimeOffset.UtcNow, Array.Empty<Finding>(), "Skipped: file changed while being read; scan again after it settles.");

        string hash = Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant();
        var findings = new List<Finding>();
        string name = Path.GetFileName(path);
        string ext = Path.GetExtension(name);
        string[] parts = name.Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2 && ExecutableExtensions.Contains("." + parts[^1]) && parts.Take(parts.Length - 1).Any(p => new[] { "pdf", "doc", "docx", "xls", "xlsx", "jpg", "jpeg", "png", "txt", "mp3", "mp4" }.Contains(p, StringComparer.OrdinalIgnoreCase)))
            findings.Add(new("double-extension", FindingSeverity.Review, "Misleading double extension", "The filename contains a document/media suffix followed by an executable or script suffix. This is an indicator only; it does not prove malicious content."));
        if (Headers.TryGetValue(ext, out var expected) && headCount >= expected.Length && !head.AsSpan(0, expected.Length).SequenceEqual(expected))
            findings.Add(new("extension-header-mismatch", FindingSeverity.Informational, "Extension/content mismatch", "The leading bytes do not match the common file signature expected for this extension. Some valid formats can use variants."));
        if (eicar)
            findings.Add(new("eicar-test-string", FindingSeverity.High, "EICAR test string present", "A published antivirus test string was found as literal bytes. This is a test pattern, not proof that a real threat was found."));
        if (findings.Count == 0)
            findings.Add(new("no-indicator", FindingSeverity.None, "No configured indicator matched", "This limited static check is not an antivirus verdict and does not establish that the file is safe."));
        return new(path, initialLength, hash, DateTimeOffset.UtcNow, findings, "Scanned (static indicators only)");
    }
}
