namespace BRQMouseStudio;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(true, @"Local\BRQMouseStudio_SingleInstance", out bool created);
        if (!created)
        {
            MessageBox.Show("BRQ Mouse Studio is already running.", "BRQ Mouse Studio", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        ApplicationConfiguration.Initialize();
        if (!RunLicenseGate()) return;
        Application.Run(new MainForm());
    }

    private static bool RunLicenseGate()
    {
        try
        {
            if (LicenseService.EnsureAuthorizedAsync().GetAwaiter().GetResult()) return true;
        }
        catch
        {
            // Network/service failure is not treated as proof that an activation code is invalid.
        }

        using var activation = new LicenseActivationForm();
        if (activation.ShowDialog() != DialogResult.OK || !LicenseService.IsAuthorized)
        {
            MessageBox.Show("يلزم تفعيل صالح لتشغيل الأدوات.\r\nA valid license is required to use the tools.", "BRQ Mouse Studio", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }
        return true;
    }
}
