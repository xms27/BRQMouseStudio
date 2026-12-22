using BRQFileSentinel.Core;
using BRQFileSentinel.Infrastructure;

namespace BRQFileSentinel.UI;

internal sealed class SettingsForm : Form
{
    private readonly ListBox folders = new() { Dock = DockStyle.Fill, IntegralHeight = false };
    private readonly ListBox exclusions = new() { Dock = DockStyle.Fill, IntegralHeight = false };
    private readonly CheckBox realtime = new() { Text = "Enable limited real-time monitoring (File Sentinel editions)", AutoSize = true };
    private readonly CheckBox startup = new() { Text = "Start BRQ File Sentinel when I sign in (optional)", AutoSize = true };
    private readonly NumericUpDown interval = new() { Minimum = 1, Maximum = 168, Value = 24, Width = 100 };
    private readonly LicenseState license;
    public SentinelSettings? Result { get; private set; }

    public SettingsForm(SentinelSettings current, LicenseState license)
    {
        this.license = license;
        Text = "BRQ File Sentinel — Settings"; Size = new(740, 600); MinimumSize = new(680, 520); StartPosition = FormStartPosition.CenterParent; BackColor = Color.FromArgb(18, 16, 23); ForeColor = Color.WhiteSmoke; Font = new Font("Segoe UI", 9.5F);
        folders.Items.AddRange(current.MonitoredFolders.Cast<object>().ToArray()); exclusions.Items.AddRange(current.Exclusions.Cast<object>().ToArray()); realtime.Checked = current.RealTimeEnabled; startup.Checked = StartupRegistration.IsEnabled(); interval.Value = Math.Clamp(current.ScheduleIntervalHours, 1, 168);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18), ColumnCount = 2, RowCount = 6 }; layout.ColumnStyles.Add(new(SizeType.Percent, 50)); layout.ColumnStyles.Add(new(SizeType.Percent, 50)); layout.RowStyles.Add(new(SizeType.Absolute, 28)); layout.RowStyles.Add(new(SizeType.Percent, 55)); layout.RowStyles.Add(new(SizeType.Absolute, 30)); layout.RowStyles.Add(new(SizeType.Percent, 45)); layout.RowStyles.Add(new(SizeType.Absolute, 72)); layout.RowStyles.Add(new(SizeType.Absolute, 44)); Controls.Add(layout);
        layout.Controls.Add(new Label { Text = "Monitored folders", AutoSize = true }, 0, 0); layout.Controls.Add(new Label { Text = "Excluded paths (local only)", AutoSize = true }, 1, 0); layout.Controls.Add(folders, 0, 1); layout.Controls.Add(exclusions, 1, 1);
        var folderButtons = new FlowLayoutPanel { Dock = DockStyle.Fill }; var add = Button("Add folder"); add.Click += (_, _) => { using var d = new FolderBrowserDialog(); if (d.ShowDialog(this) == DialogResult.OK && !folders.Items.Contains(d.SelectedPath)) folders.Items.Add(d.SelectedPath); }; var remove = Button("Remove selected"); remove.Click += (_, _) => { if (folders.SelectedIndex >= 0) folders.Items.RemoveAt(folders.SelectedIndex); }; folderButtons.Controls.AddRange(new Control[] { add, remove }); layout.Controls.Add(folderButtons, 0, 2);
        var excludeButtons = new FlowLayoutPanel { Dock = DockStyle.Fill }; var addEx = Button("Add exclusion"); addEx.Click += (_, _) => { using var d = new FolderBrowserDialog(); if (d.ShowDialog(this) == DialogResult.OK && !exclusions.Items.Contains(d.SelectedPath)) exclusions.Items.Add(d.SelectedPath); }; var removeEx = Button("Remove selected"); removeEx.Click += (_, _) => { if (exclusions.SelectedIndex >= 0) exclusions.Items.RemoveAt(exclusions.SelectedIndex); }; excludeButtons.Controls.AddRange(new Control[] { addEx, removeEx }); layout.Controls.Add(excludeButtons, 1, 2);
        var options = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown }; options.Controls.Add(realtime); options.Controls.Add(new Label { Text = "Scheduled scan interval (hours). Runs only while the app is open:", AutoSize = true }); options.Controls.Add(interval); options.Controls.Add(startup); options.Controls.Add(new Label { Text = "Startup adds a current-user Run entry only after you enable it. No Windows service or admin rights.", AutoSize = true, ForeColor = Color.Silver }); layout.Controls.Add(options, 0, 4); layout.SetColumnSpan(options, 2);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft }; var save = Button("Save settings"); save.Click += (_, _) => Save(current); var cancel = Button("Cancel"); cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); }; actions.Controls.AddRange(new Control[] { save, cancel }); layout.Controls.Add(actions, 0, 5); layout.SetColumnSpan(actions, 2);
        if (!license.AllowsRealtime) realtime.Enabled = false;
        if (!license.AllowsSchedules) interval.Enabled = false;
        if (!license.AllowsMultiFolder && folders.Items.Count > 1) { while (folders.Items.Count > 1) folders.Items.RemoveAt(folders.Items.Count - 1); }
    }

    private void Save(SentinelSettings current)
    {
        var folderList = folders.Items.Cast<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (folderList.Count == 0) { MessageBox.Show(this, "Select at least one monitored folder."); return; }
        int cap = license.Edition == "ultimate" ? 20 : license.Edition == "pro" ? 5 : 1;
        if (folderList.Count > cap) { MessageBox.Show(this, $"Your edition supports up to {cap} monitored folder(s)."); return; }
        if (startup.Checked != StartupRegistration.IsEnabled())
        {
            if (startup.Checked && MessageBox.Show(this, "Allow BRQ File Sentinel to start when you sign in? This writes one current-user startup entry. No elevated service is installed.", "Windows startup consent", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            try { StartupRegistration.SetEnabled(startup.Checked); } catch (Exception ex) { MessageBox.Show(this, "Could not update startup setting: " + ex.GetType().Name); return; }
        }
        Result = current with { MonitoredFolders = folderList, Exclusions = exclusions.Items.Cast<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToList(), RealTimeEnabled = realtime.Checked && license.AllowsRealtime, StartWithWindows = startup.Checked, ScheduleIntervalHours = (int)interval.Value };
        DialogResult = DialogResult.OK; Close();
    }
    private static Button Button(string text) => new() { Text = text, AutoSize = true, Height = 30, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(101, 62, 166), ForeColor = Color.White };
}
