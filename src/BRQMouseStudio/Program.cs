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
        Application.Run(new MainForm());
    }
}
