using BRQFileSentinel.Core;
using BRQFileSentinel.Infrastructure;
using BRQFileSentinel.Licensing;

namespace BRQFileSentinel.UI;

internal sealed class StartupForm : Form
{
    private readonly LicenseClient client;
    private readonly LocalStore store;
    private readonly TextBox code = new() { PlaceholderText = "BRQ-XXXX-XXXX-XXXX", Width = 330 };
    private readonly Label message = new() { AutoSize = true, MaximumSize = new Size(430, 0) };
    private readonly Button activate = new() { Text = "تفعيل / Activate", AutoSize = true };
    public LicenseState? State { get; private set; }

    public StartupForm(LicenseClient client, LocalStore store)
    {
        this.client = client; this.store = store;
        Text = "BRQ File Sentinel — License"; Size = new(560, 350); MinimumSize = new(500, 320); StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(15, 14, 19); ForeColor = Color.WhiteSmoke; Font = new Font("Segoe UI", 10F);
        var box = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(30), RowCount = 7, ColumnCount = 1 };
        box.RowStyles.Add(new RowStyle(SizeType.Absolute, 48)); box.RowStyles.Add(new RowStyle(SizeType.Absolute, 38)); box.RowStyles.Add(new RowStyle(SizeType.Absolute, 42)); box.RowStyles.Add(new RowStyle(SizeType.Absolute, 44)); box.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); box.RowStyles.Add(new RowStyle(SizeType.Absolute, 38)); box.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        Controls.Add(box);
        box.Controls.Add(new Label { Text = "BRQ  /  FILE SENTINEL", Font = new Font("Segoe UI Semibold", 16, FontStyle.Bold), ForeColor = Color.FromArgb(190, 146, 255), Dock = DockStyle.Fill }, 0, 0);
        box.Controls.Add(new Label { Text = "File analysis, event history and quarantine stay on this PC. License checks use BRQ over HTTPS.", Dock = DockStyle.Fill, AutoSize = true }, 0, 1);
        code.Dock = DockStyle.Fill; box.Controls.Add(code, 0, 2);
        activate.BackColor = Color.FromArgb(126, 75, 205); activate.ForeColor = Color.White; activate.FlatStyle = FlatStyle.Flat; activate.Click += async (_, _) => await ActivateAsync(); box.Controls.Add(activate, 0, 3);
        message.Dock = DockStyle.Fill; message.Text = "Enter your BRQ subscription code. Paid editions also activate BRQ Mouse Studio with the same code; the free trial is for File Sentinel only."; box.Controls.Add(message, 0, 4);
        var cancel = new Button { Text = "Exit", AutoSize = true, FlatStyle = FlatStyle.Flat }; cancel.Click += (_, _) => Close(); box.Controls.Add(cancel, 0, 5);
        box.Controls.Add(new Label { Text = "This application does not execute scanned files or replace Windows Defender.", ForeColor = Color.Silver, AutoSize = true }, 0, 6);
        Shown += async (_, _) => await CheckExistingAsync();
    }

    private async Task CheckExistingAsync()
    {
        activate.Enabled = false;
        message.Text = "Checking the license with BRQ…";
        try
        {
            State = await client.EnsureValidAsync();
            if (State.IsValid) { DialogResult = DialogResult.OK; Close(); return; }
            message.Text = "No valid File Sentinel license was confirmed. Connect to the internet to activate or verify.";
        }
        catch { message.Text = "Could not verify the license. Check internet access and try again."; }
        finally { activate.Enabled = true; }
    }

    private async Task ActivateAsync()
    {
        if (string.IsNullOrWhiteSpace(code.Text)) { message.Text = "Enter your activation code."; return; }
        activate.Enabled = false;
        try
        {
            State = await client.ActivateAsync(code.Text.Trim());
            await store.AppendEventAsync(new(DateTimeOffset.UtcNow, EventKind.License, "", "File Sentinel license activated for " + State.Edition));
            DialogResult = DialogResult.OK; Close();
        }
        catch (Exception ex) { message.Text = "Activation failed: " + ex.Message; }
        finally { activate.Enabled = true; }
    }
}
