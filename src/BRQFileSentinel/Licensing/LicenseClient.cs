using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;
using BRQFileSentinel.Core;

namespace BRQFileSentinel.Licensing;

public sealed class LicenseClient
{
    private const string BaseUrl = "https://brqmouse-ec7vgpt6.manus.space/api/file-sentinel/license/";
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(12) };
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("BRQFileSentinel-License-v1");
    public string DeviceHash { get; } = ComputeDeviceHash();
    private sealed record SavedLicense(string Token, string PublicKey, string Edition, DateTimeOffset LastVerifiedUtc);

    public async Task<LicenseState> EnsureValidAsync(CancellationToken ct = default)
    {
        var saved = Load();
        if (saved is null || !VerifyToken(saved.Token, saved.PublicKey, saved.Edition, out var expiry)) return LicenseState.Invalid("License missing or invalid.");
        try
        {
            using var response = await Http.PostAsync(BaseUrl + "verify", JsonContent(new { token = saved.Token, deviceHash = DeviceHash }), ct);
            if (!response.IsSuccessStatusCode)
            {
                if (response.StatusCode is HttpStatusCode.TooManyRequests || (int)response.StatusCode >= 500) return OfflineGrace(saved, expiry);
                return LicenseState.Invalid("License is disabled or no longer valid.");
            }
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            var root = doc.RootElement;
            if (!root.TryGetProperty("ok", out var ok) || ok.ValueKind != JsonValueKind.True) return LicenseState.Invalid("Server did not confirm the license.");
            string token = root.GetProperty("token").GetString()!;
            string key = ReadKey(root.GetProperty("publicKey"));
            string edition = root.GetProperty("plan").GetString() ?? "";
            if (!VerifyToken(token, key, edition, out expiry)) return LicenseState.Invalid("License response failed local verification.");
            Save(new(token, key, edition, DateTimeOffset.UtcNow));
            return new(true, edition, expiry, null);
        }
        catch (HttpRequestException) { return OfflineGrace(saved, expiry); }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested) { return OfflineGrace(saved, expiry); }
        catch (JsonException) { return LicenseState.Invalid("Invalid license service response."); }
    }

    public async Task<LicenseState> ActivateAsync(string code, CancellationToken ct = default)
    {
        using var response = await Http.PostAsync(BaseUrl + "activate", JsonContent(new { code, deviceHash = DeviceHash }), ct);
        string body = await response.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        if (!root.TryGetProperty("ok", out var ok) || ok.ValueKind != JsonValueKind.True)
        {
            string error = root.TryGetProperty("error", out var e) ? e.GetString() ?? "" : "";
            throw new InvalidOperationException(error switch { "device_mismatch" => "This license is bound to another device.", "device_limit_reached" => "This subscription has reached its device limit for File Sentinel.", "license_expired" => "This subscription has expired.", "product_not_in_trial" => "The free trial applies to File Sentinel only.", "license_unavailable" => "Code is invalid, disabled, or not issued for File Sentinel.", "invalid_plan" => "License plan is invalid.", _ => "License activation was rejected." });
        }
        string token = root.GetProperty("token").GetString() ?? throw new CryptographicException("Missing token.");
        string publicKey = ReadKey(root.GetProperty("publicKey"));
        string edition = root.GetProperty("plan").GetString() ?? throw new CryptographicException("Missing plan.");
        if (!VerifyToken(token, publicKey, edition, out var expiry)) throw new CryptographicException("License signature or claims could not be verified.");
        Save(new(token, publicKey, edition, DateTimeOffset.UtcNow));
        return new(true, edition, expiry, null);
    }

    private static LicenseState OfflineGrace(SavedLicense saved, DateTimeOffset expiry)
    {
        var age = DateTimeOffset.UtcNow - saved.LastVerifiedUtc;
        return expiry > DateTimeOffset.UtcNow && age >= TimeSpan.Zero && age <= TimeSpan.FromHours(72)
            ? new(true, saved.Edition, expiry, "Offline grace period; online verification will resume when available.")
            : LicenseState.Invalid("License verification requires an internet connection.");
    }

    private bool VerifyToken(string token, string keyJson, string expectedPlan, out DateTimeOffset expiry)
    {
        expiry = DateTimeOffset.MinValue;
        try
        {
            var parts = token.Split('.'); if (parts.Length != 3) return false;
            using var keyDoc = JsonDocument.Parse(keyJson); var key = keyDoc.RootElement;
            if (key.GetProperty("kty").GetString() != "EC" || key.GetProperty("crv").GetString() != "P-256") return false;
            using var ecdsa = ECDsa.Create(new ECParameters { Curve = ECCurve.NamedCurves.nistP256, Q = new ECPoint { X = FromB64(key.GetProperty("x").GetString()!), Y = FromB64(key.GetProperty("y").GetString()!) } });
            using var header = JsonDocument.Parse(FromB64(parts[0])); if (header.RootElement.GetProperty("alg").GetString() != "ES256") return false;
            if (!ecdsa.VerifyData(Encoding.ASCII.GetBytes(parts[0] + "." + parts[1]), FromB64(parts[2]), HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation)) return false;
            using var payload = JsonDocument.Parse(FromB64(parts[1])); var p = payload.RootElement;
            if (p.GetProperty("iss").GetString() != "brqmouse-license" || p.GetProperty("aud").GetString() != "brq-file-sentinel-client") return false;
            if (p.GetProperty("product").GetString() != "file-sentinel" || p.GetProperty("plan").GetString() != expectedPlan || !new[] { "free-trial", "starter", "pro", "ultimate" }.Contains(expectedPlan)) return false;
            if (p.GetProperty("deviceHash").GetString() != DeviceHash) return false;
            expiry = DateTimeOffset.FromUnixTimeSeconds(p.GetProperty("exp").GetInt64());
            return expiry > DateTimeOffset.UtcNow && ecdsa.KeySize == 256;
        }
        catch { return false; }
    }

    private static string ReadKey(JsonElement value) => value.ValueKind == JsonValueKind.String ? value.GetString()! : value.GetRawText();
    private static byte[] FromB64(string value) => Convert.FromBase64String(value.Replace('-', '+').Replace('_', '/') + new string('=', (4 - value.Length % 4) % 4));
    private static StringContent JsonContent(object data) => new(JsonSerializer.Serialize(data), Encoding.UTF8, "application/json");
    private static string StoreFile => Path.Combine(AppPaths.Root, "license.dat");
    private static void Save(SavedLicense data)
    {
        Directory.CreateDirectory(AppPaths.Root);
        var bytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(data)), Entropy, DataProtectionScope.CurrentUser);
        File.WriteAllBytes(StoreFile, bytes);
    }
    private static SavedLicense? Load()
    {
        try { return JsonSerializer.Deserialize<SavedLicense>(ProtectedData.Unprotect(File.ReadAllBytes(StoreFile), Entropy, DataProtectionScope.CurrentUser)); }
        catch { return null; }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool GetVolumeInformation(string rootPathName, StringBuilder? volumeNameBuffer, int volumeNameSize, out uint volumeSerialNumber, out uint maximumComponentLength, out uint fileSystemFlags, StringBuilder? fileSystemNameBuffer, int fileSystemNameSize);
    private static string ComputeDeviceHash()
    {
        string guid = ""; try { guid = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Cryptography", "MachineGuid", "")?.ToString() ?? ""; } catch { }
        string root = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.System)) ?? "C:\\"; string serial = "unknown";
        if (GetVolumeInformation(root, null, 0, out uint value, out _, out _, null, 0)) serial = value.ToString("X8");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("BRQFileSentinel|" + guid + "|" + serial))).ToLowerInvariant();
    }
}
