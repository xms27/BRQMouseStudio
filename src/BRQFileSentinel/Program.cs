using BRQFileSentinel.Core;
using BRQFileSentinel.Infrastructure;
using BRQFileSentinel.Licensing;
using BRQFileSentinel.UI;

namespace BRQFileSentinel;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        AppPaths.Ensure();
        var store = new LocalStore();
        var license = new LicenseClient();
        using var splash = new StartupForm(license, store);
        if (splash.ShowDialog() != DialogResult.OK || splash.State is null) return;
        Application.Run(new MainForm(store, license, splash.State));
    }
}
