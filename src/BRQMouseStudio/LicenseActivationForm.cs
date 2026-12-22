using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;
using System.Runtime.InteropServices;

namespace BRQMouseStudio;

internal sealed class LicenseActivationForm : Form
{
    private readonly TextBox code = new() { Dock = DockStyle.Fill, PlaceholderText = "BRQ-XXXX-XXXX-XXXX" };
    private readonly TextBox device = new() { Dock = DockStyle.Fill, ReadOnly = true };
    private readonly Label message = new() { AutoSize = true, MaximumSize = new Size(460, 0) };
    private readonly Button activate = new() { Text = "تفعيل / Activate", AutoSize = true };
    private readonly bool arabic;

    internal LicenseActivationForm(bool arabic = true)
    {
        this.arabic = arabic;
        Text = "BRQ Mouse Studio — License / الترخيص";
        Size = new Size(600, 360);
        MinimumSize = new Size(540, 330);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(18, 15, 24);
        ForeColor = Color.WhiteSmoke;
        Font = new Font("Segoe UI", 10F);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(22), ColumnCount = 1, RowCount = 8 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        Controls.Add(layout);

        layout.Controls.Add(new Label { Text = "تفعيل BRQ Mouse Studio  /  Activate Your License", Dock = DockStyle.Fill, Font = new Font(Font, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        code.Margin = new Padding(0, 3, 0, 3);
        layout.Controls.Add(code, 0, 1);
        layout.Controls.Add(new Label { Text = "معرّف الجهاز / Device ID (SHA-256)", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 2);

        var deviceRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        deviceRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        deviceRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92));
        device.Text = LicenseService.DeviceHash;
        deviceRow.Controls.Add(device, 0, 0);
        var copyDevice = new Button { Text = "نسخ / Copy", Dock = DockStyle.Fill, FlatStyle = FlatStyle.Flat };
        copyDevice.Click += (_, _) => { try { Clipboard.SetText(device.Text); message.Text = "تم نسخ معرّف الجهاز / Device ID copied."; } catch { } };
        deviceRow.Controls.Add(copyDevice, 1, 0);
        layout.Controls.Add(deviceRow, 0, 3);

        activate.Dock = DockStyle.Left;
        activate.BackColor = Color.FromArgb(151, 91, 245);
        activate.ForeColor = Color.White;
        activate.FlatStyle = FlatStyle.Flat;
        activate.Click += async (_, _) => await ActivateAsync();
        layout.Controls.Add(activate, 0, 4);
        message.Dock = DockStyle.Fill;
        message.Text = "أدخل رمز BRQ للمتابعة. يرسل التطبيق بصمة مشتقة فقط، ولا يرسل اسم الجهاز أو تسجيلات الماكرو.\r\nEnter your BRQ code to continue. Only a derived device fingerprint is sent; no macro recordings or screen text are uploaded.";
        layout.Controls.Add(message, 0, 5);

        var support = new LinkLabel { Text = "الدعم عبر TikTok / Support: @f_k2", LinkColor = Color.FromArgb(186, 145, 255), ActiveLinkColor = Color.White, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        support.LinkClicked += (_, _) => { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://www.tiktok.com/@f_k2") { UseShellExecute = true }); } catch { } };
        layout.Controls.Add(support, 0, 6);
        layout.Controls.Add(new Label { Text = "رمز الاشتراك يفتح Mouse Studio وFile Sentinel حسب الباقة. / One subscription code works across BRQ apps; device limits depend on your plan.", Dock = DockStyle.Fill, ForeColor = Color.Silver }, 0, 7);
    }

    private async Task ActivateAsync()
    {
        if (string.IsNullOrWhiteSpace(code.Text)) { message.Text = "أدخل الرمز / Enter a code."; return; }
        activate.Enabled = false;
        try
        {
            await LicenseService.ActivateAsync(code.Text.Trim());
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (LicenseRejectedException ex) { message.Text = (arabic ? "رفض الخادم التفعيل: " : "Activation rejected: ") + ex.Message; }
        catch (Exception) { message.Text = arabic ? "تعذّر الاتصال بخادم الترخيص أو التحقق من الرد. لم يُعتبر الكود غير صالح؛ تحقق من اتصال الإنترنت وحاول مجددًا." : "Could not reach or verify the license service. The code was not deemed invalid; check your connection and try again."; }
        finally { activate.Enabled = true; }
    }
}

internal sealed class LicenseRejectedException(string message) : Exception(message);

internal static class LicenseService
{
    private const string BaseUrl = "https://brqmouse-ec7vgpt6.manus.space/api/license/";
    private const string StorePath = "BRQMouseStudio/license.dat";
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(12) };
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("BRQMouseStudio-License-v1");
    private static readonly string DeviceHashValue = ComputeDeviceHash();
    internal static string DeviceHash => DeviceHashValue;
    internal static bool IsAuthorized { get; private set; }

    private sealed record LicenseRecord(string Token, string PublicKey, DateTimeOffset LastVerifiedUtc);

    internal static async Task<bool> EnsureAuthorizedAsync()
    {
        LicenseRecord? record = Load();
        if (record is null || !VerifyToken(record.Token, record.PublicKey, DeviceHashValue, out _)) return false;
        try
        {
            using var response = await Http.PostAsync(BaseUrl + "verify", JsonContent(new { token = record.Token, deviceHash = DeviceHashValue }));
            if (!response.IsSuccessStatusCode)
            {
                if (response.StatusCode is HttpStatusCode.TooManyRequests || (int)response.StatusCode >= 500)
                    return OfflineGrace(record);
                return false;
            }
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            if (!doc.RootElement.TryGetProperty("ok", out var ok) || ok.ValueKind != JsonValueKind.True) return false;
            string renewedToken = doc.RootElement.GetProperty("token").GetString() ?? throw new CryptographicException("Missing renewed token.");
            string publicKey = ReadPublicKey(doc.RootElement.GetProperty("publicKey"));
            if (!VerifyToken(renewedToken, publicKey, DeviceHashValue, out _)) throw new CryptographicException("Invalid renewed token.");
            Save(new LicenseRecord(renewedToken, publicKey, DateTimeOffset.UtcNow));
            IsAuthorized = true;
            return true;
        }
        catch (HttpRequestException) { return OfflineGrace(record); }
        catch (TaskCanceledException) { return OfflineGrace(record); }
    }

    internal static async Task ActivateAsync(string activationCode)
    {
        using var response = await Http.PostAsync(BaseUrl + "activate", JsonContent(new { code = activationCode, deviceHash = DeviceHashValue }));
        string body = await response.Content.ReadAsStringAsync();
        JsonDocument doc;
        try { doc = JsonDocument.Parse(body); }
        catch (JsonException) { throw new HttpRequestException("Invalid service response."); }
        using (doc)
        {
            var root = doc.RootElement;
            bool ok = root.TryGetProperty("ok", out var okProp) && okProp.ValueKind == JsonValueKind.True;
            if (!ok)
            {
                string error = root.TryGetProperty("error", out var errorValue) ? errorValue.GetString() ?? "" : "";
                if ((int)response.StatusCode is 400 or 403)
                    throw new LicenseRejectedException(error switch { "device_mismatch" => "هذا الكود مرتبط بجهاز آخر. تواصل مع الدعم لإعادة التعيين.", "device_limit_reached" => "وصل الاشتراك إلى حد الأجهزة المسموح به لهذا البرنامج.", "license_expired" => "انتهى الاشتراك.", "product_not_in_trial" => "التجربة المجانية خاصة بـFile Sentinel فقط.", "license_unavailable" => "الكود غير صالح أو معطّل.", _ => "تحقق من الكود وحاول مجددًا." });
                throw new HttpRequestException("License service temporarily unavailable.");
            }

            string token = root.GetProperty("token").GetString() ?? throw new CryptographicException("Missing token.");
            string publicKey = ReadPublicKey(root.GetProperty("publicKey"));
            // The first signing key is accepted over HTTPS with normal OS certificate validation.
            // The key is then DPAPI-protected locally and every later token is signature-checked.
            if (!VerifyToken(token, publicKey, DeviceHashValue, out _)) throw new CryptographicException("The token signature or claims could not be verified.");

            using var verifyResponse = await Http.PostAsync(BaseUrl + "verify", JsonContent(new { token, deviceHash = DeviceHashValue }));
            if (!verifyResponse.IsSuccessStatusCode) throw new HttpRequestException("Follow-up license verification failed.");
            using var verifyDoc = JsonDocument.Parse(await verifyResponse.Content.ReadAsStringAsync());
            if (!verifyDoc.RootElement.TryGetProperty("ok", out var verified) || verified.ValueKind != JsonValueKind.True)
                throw new LicenseRejectedException("لم يؤكد الخادم حالة الترخيص. حاول مجددًا / The server could not confirm this license.");
            string renewedToken = verifyDoc.RootElement.GetProperty("token").GetString() ?? throw new CryptographicException("Missing renewed token.");
            publicKey = ReadPublicKey(verifyDoc.RootElement.GetProperty("publicKey"));
            if (!VerifyToken(renewedToken, publicKey, DeviceHashValue, out _)) throw new CryptographicException("Invalid renewed token.");
            Save(new LicenseRecord(renewedToken, publicKey, DateTimeOffset.UtcNow));
            IsAuthorized = true;
        }
    }

    private static bool OfflineGrace(LicenseRecord record)
    {
        if (!VerifyToken(record.Token, record.PublicKey, DeviceHashValue, out DateTimeOffset expiry)) return false;
        TimeSpan age = DateTimeOffset.UtcNow - record.LastVerifiedUtc;
        IsAuthorized = expiry > DateTimeOffset.UtcNow && age >= TimeSpan.Zero && age <= TimeSpan.FromHours(72);
        return IsAuthorized;
    }

    private static string ReadPublicKey(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString() ?? throw new CryptographicException("Missing public key."),
        JsonValueKind.Object => value.GetRawText(),
        _ => throw new CryptographicException("Invalid public key format.")
    };

    private static bool VerifyToken(string token, string publicKeyJson, string deviceHash, out DateTimeOffset expiry)
    {
        expiry = DateTimeOffset.MinValue;
        try
        {
            string[] parts = token.Split('.');
            if (parts.Length != 3) return false;
            using var keyDoc = JsonDocument.Parse(publicKeyJson);
            var key = keyDoc.RootElement;
            if (!key.TryGetProperty("kty", out var kty) || kty.GetString() != "EC" || !key.TryGetProperty("crv", out var curve) || curve.GetString() != "P-256") return false;
            using var ecdsa = ECDsa.Create(new ECParameters { Curve = ECCurve.NamedCurves.nistP256, Q = new ECPoint { X = FromB64Url(key.GetProperty("x").GetString()!), Y = FromB64Url(key.GetProperty("y").GetString()!) } });
            using var header = JsonDocument.Parse(FromB64Url(parts[0]));
            if (!header.RootElement.TryGetProperty("alg", out var alg) || alg.GetString() != "ES256") return false;
            if (key.TryGetProperty("kid", out var kid) && header.RootElement.TryGetProperty("kid", out var tokenKid) && kid.GetString() != tokenKid.GetString()) return false;
            byte[] signed = Encoding.ASCII.GetBytes(parts[0] + "." + parts[1]);
            if (!ecdsa.VerifyData(signed, FromB64Url(parts[2]), HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation)) return false;
            using var payload = JsonDocument.Parse(FromB64Url(parts[1]));
            var p = payload.RootElement;
            if (!p.TryGetProperty("exp", out var exp) || !exp.TryGetInt64(out long seconds)) return false;
            expiry = DateTimeOffset.FromUnixTimeSeconds(seconds);
            if (!p.TryGetProperty("iss", out var iss) || iss.GetString() != "brqmouse-license") return false;
            if (!p.TryGetProperty("aud", out var aud) || !(aud.ValueKind == JsonValueKind.String ? aud.GetString() == "brqmouse-client" : aud.ValueKind == JsonValueKind.Array && aud.EnumerateArray().Any(x => x.GetString() == "brqmouse-client"))) return false;
            if (!p.TryGetProperty("deviceHash", out var claim) || claim.GetString() != deviceHash) return false;
            if (!p.TryGetProperty("lid", out var licenseId) || string.IsNullOrWhiteSpace(licenseId.ToString())) return false;
            if (p.TryGetProperty("iat", out var iat) && iat.TryGetInt64(out long issuedAt) && issuedAt > DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeSeconds()) return false;
            if (p.TryGetProperty("nbf", out var nbf) && nbf.TryGetInt64(out long notBefore) && notBefore > DateTimeOffset.UtcNow.ToUnixTimeSeconds()) return false;
            return expiry > DateTimeOffset.UtcNow && ecdsa.KeySize == 256;
        }
        catch { return false; }
    }

    private static byte[] FromB64Url(string value) => Convert.FromBase64String(value.Replace('-', '+').Replace('_', '/') + new string('=', (4 - value.Length % 4) % 4));
    private static StringContent JsonContent(object value) => new(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json");
    private static string StoreFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), StorePath);

    private static void Save(LicenseRecord value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(StoreFile)!);
        byte[] data = ProtectedData.Protect(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value)), Entropy, DataProtectionScope.CurrentUser);
        File.WriteAllBytes(StoreFile, data);
    }

    private static LicenseRecord? Load()
    {
        try { return JsonSerializer.Deserialize<LicenseRecord>(ProtectedData.Unprotect(File.ReadAllBytes(StoreFile), Entropy, DataProtectionScope.CurrentUser)); }
        catch { return null; }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetVolumeInformation(string rootPathName, StringBuilder? volumeNameBuffer, int volumeNameSize, out uint volumeSerialNumber, out uint maximumComponentLength, out uint fileSystemFlags, StringBuilder? fileSystemNameBuffer, int fileSystemNameSize);

    private static string ComputeDeviceHash()
    {
        string machineGuid = "";
        try { machineGuid = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Cryptography", "MachineGuid", "")?.ToString() ?? ""; } catch { }
        string driveRoot = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.System)) ?? "C:\\";
        string serial = "unknown";
        if (GetVolumeInformation(driveRoot, null, 0, out uint volumeSerial, out _, out _, null, 0)) serial = volumeSerial.ToString("X8");
        byte[] digest = SHA256.HashData(Encoding.UTF8.GetBytes("BRQMouseStudio|" + machineGuid + "|" + serial));
        return Convert.ToHexString(digest).ToLowerInvariant();
    }
}
