using BRQFileSentinel.Core;
using BRQFileSentinel.Infrastructure;
using BRQFileSentinel.Licensing;

namespace BRQFileSentinel.UI;

internal sealed class MainForm : Form
{
    private static readonly Color Background = Color.FromArgb(15, 14, 19), Panel = Color.FromArgb(25, 23, 32), Purple = Color.FromArgb(159, 103, 238), Muted = Color.FromArgb(169, 165, 180);
    private readonly LocalStore store; private readonly LicenseClient licenseClient; private LicenseState license;
    private readonly StaticScanner scanner = new(); private readonly ScanCoordinator scans; private readonly MonitorService monitor; private readonly ScanScheduler scheduler; private readonly QuarantineManager quarantine; private SentinelSettings settings = new();
    private readonly TabControl tabs = new() { Dock = DockStyle.Fill }; private readonly Label status = new() { AutoSize = true }; private readonly Label editionBadge = new() { AutoSize = true, ForeColor = Purple };
    private readonly ListView activity = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = false };
    private readonly ListView alertList = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = false };
    private readonly ListView quarantineList = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true };
    private readonly TextBox output = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, BackColor = Panel, ForeColor = Color.WhiteSmoke, BorderStyle = BorderStyle.None };
    private CancellationTokenSource? scanCts;

    public MainForm(LocalStore store, LicenseClient licenseClient, LicenseState license)
    {
        this.store = store; this.licenseClient = licenseClient; this.license = license;
        scans = new(store, scanner); monitor = new(store, scanner); scheduler = new(store, scans); quarantine = new(store);
        scans.FileScanned += ShowResult; scans.Progress += AddMessage; monitor.ResultReady += ShowResult; monitor.Error += AddMessage;
        Text = "BRQ File Sentinel"; StartPosition = FormStartPosition.CenterScreen; MinimumSize = new(980, 660); Size = new(1320, 850); BackColor = Background; ForeColor = Color.WhiteSmoke; Font = new Font("Segoe UI", 9.5F);
        BuildShell();
        Shown += async (_, _) => await InitializeAsync();
        FormClosing += (_, _) => { monitor.Stop(); scheduler.Stop(); scanCts?.Cancel(); };
    }

    private void BuildShell()
    {
        var shell = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Background }; shell.ColumnStyles.Add(new(SizeType.Absolute, 210)); shell.ColumnStyles.Add(new(SizeType.Percent, 100)); Controls.Add(shell);
        var side = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(19, 17, 24), Padding = new Padding(14) }; shell.Controls.Add(side, 0, 0);
        var sideLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 9 }; side.Controls.Add(sideLayout);
        sideLayout.Controls.Add(new Label { Text = "BRQ\nFILE SENTINEL", Font = new Font("Segoe UI Semibold", 16, FontStyle.Bold), ForeColor = Purple, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        string[] names = { "Overview", "File activity", "Quarantine", "Settings", "Alerts" };
        string[] tips = { "Security overview", "Recent file events", "Review or restore held files", "Folders, exclusions and schedule", "Items that need review" };
        for (int i = 0; i < names.Length; i++) { int idx = i; var b = new Button { Text = names[i], Tag = tips[i], Dock = DockStyle.Top, Height = 42, TextAlign = ContentAlignment.MiddleLeft, FlatStyle = FlatStyle.Flat, ForeColor = Color.WhiteSmoke, BackColor = Color.FromArgb(19, 17, 24) }; b.FlatAppearance.BorderSize = 0; b.Click += (_, _) => tabs.SelectedIndex = idx; sideLayout.Controls.Add(b, 0, i + 1); }
        sideLayout.Controls.Add(new Label { Text = "Local file data\nBRQ license service only", ForeColor = Muted, Dock = DockStyle.Bottom, AutoSize = true }, 0, 8);
        var main = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(24, 18, 24, 12) }; main.RowStyles.Add(new(SizeType.Absolute, 62)); main.RowStyles.Add(new(SizeType.Percent, 100)); shell.Controls.Add(main, 1, 0);
        var head = new Panel { Dock = DockStyle.Fill }; head.Controls.Add(new Label { Text = "Security Overview", Font = new Font("Segoe UI Semibold", 18, FontStyle.Bold), AutoSize = true, Location = new Point(0, 12) }); editionBadge.Location = new Point(278, 19); head.Controls.Add(editionBadge); var licenseButton = Button("License", 110); licenseButton.Anchor = AnchorStyles.Top | AnchorStyles.Right; licenseButton.Location = new Point(Width - 250, 4); licenseButton.Click += async (_, _) => await RecheckLicenseAsync(); head.Controls.Add(licenseButton); main.Controls.Add(head, 0, 0);
        tabs.Appearance = TabAppearance.FlatButtons; tabs.ItemSize = new Size(0, 1); tabs.SizeMode = TabSizeMode.Fixed;
        var overview = new TabPage("Overview") { BackColor = Background }; BuildOverview(overview); tabs.TabPages.Add(overview);
        var events = new TabPage("Activity") { BackColor = Background }; BuildActivity(events); tabs.TabPages.Add(events);
        var quarantinePage = new TabPage("Quarantine") { BackColor = Background }; BuildQuarantine(quarantinePage); tabs.TabPages.Add(quarantinePage);
        var settingsPage = new TabPage("Settings") { BackColor = Background }; BuildSettings(settingsPage); tabs.TabPages.Add(settingsPage);
        var alerts = new TabPage("Alerts") { BackColor = Background }; BuildAlerts(alerts); tabs.TabPages.Add(alerts);
        main.Controls.Add(tabs, 0, 1);
    }

    private void BuildOverview(TabPage page)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4, Padding = new Padding(0, 12, 0, 0) }; layout.ColumnStyles.Add(new(SizeType.Percent, 62)); layout.ColumnStyles.Add(new(SizeType.Percent, 38)); layout.RowStyles.Add(new(SizeType.Absolute, 125)); layout.RowStyles.Add(new(SizeType.Absolute, 118)); layout.RowStyles.Add(new(SizeType.Percent, 100)); layout.RowStyles.Add(new(SizeType.Absolute, 42)); page.Controls.Add(layout);
        var hero = Card(); hero.Controls.Add(new Label { Text = "Protection status", ForeColor = Muted, AutoSize = true, Location = new Point(18, 16) }); hero.Controls.Add(new Label { Text = "●  File monitoring available", ForeColor = Color.FromArgb(174, 224, 188), Font = new Font("Segoe UI Semibold", 16, FontStyle.Bold), AutoSize = true, Location = new Point(18, 44) }); hero.Controls.Add(new Label { Text = "Analysis is static. A finding is an indicator, not a malware verdict.", ForeColor = Muted, AutoSize = true, Location = new Point(20, 82) }); layout.Controls.Add(hero, 0, 0); layout.SetColumnSpan(hero, 2);
        var files = StatCard("Files monitored", "—"); var today = StatCard("Events today", "0"); layout.Controls.Add(files, 0, 1); layout.Controls.Add(today, 1, 1);
        var actions = Card(); actions.Controls.Add(new Label { Text = "Quick actions", ForeColor = Purple, Font = new Font("Segoe UI Semibold", 12, FontStyle.Bold), AutoSize = true, Location = new Point(18, 16) });
        var scan = Button("Run quick scan", 180); scan.Location = new Point(18, 52); scan.Click += async (_, _) => await QuickScanAsync(); actions.Controls.Add(scan);
        var choose = Button("Choose folder…", 160); choose.Location = new Point(215, 52); choose.Click += async (_, _) => { using var d = new FolderBrowserDialog { Description = "Choose a folder to scan locally" }; if (d.ShowDialog(this) == DialogResult.OK) await ScanFolderAsync(d.SelectedPath); }; actions.Controls.Add(choose);
        var monitorBtn = Button(settings.RealTimeEnabled ? "Pause monitoring" : "Start monitoring", 180); monitorBtn.Location = new Point(18, 102); monitorBtn.Click += async (_, _) => await ToggleMonitoringAsync(monitorBtn); actions.Controls.Add(monitorBtn); layout.Controls.Add(actions, 0, 2);
        var recent = Card(); recent.Controls.Add(new Label { Text = "Recent alerts", ForeColor = Purple, Font = new Font("Segoe UI Semibold", 12, FontStyle.Bold), AutoSize = true, Location = new Point(18, 16) }); recent.Controls.Add(output); layout.Controls.Add(recent, 1, 2);
        var statusLine = new Panel { Dock = DockStyle.Fill }; status.Dock = DockStyle.Fill; status.ForeColor = Muted; status.Text = "No scan running."; statusLine.Controls.Add(status); layout.Controls.Add(statusLine, 0, 3); var checkUpdate = Button("Check GitHub updates", 190); checkUpdate.Anchor = AnchorStyles.Right | AnchorStyles.Top; checkUpdate.Location = new Point(350, 3); checkUpdate.Click += async (_, _) => await CheckUpdatesAsync(); statusLine.Controls.Add(checkUpdate);
    }

    private void BuildActivity(TabPage page)
    {
        activity.Columns.Add("Time", 170); activity.Columns.Add("Event", 125); activity.Columns.Add("File", 420); activity.Columns.Add("Finding / status", 340);
        activity.DoubleClick += (_, _) => { if (activity.SelectedItems.Count > 0) { var p = activity.SelectedItems[0].Tag as string; if (!string.IsNullOrWhiteSpace(p) && File.Exists(p)) OpenResult(p); } };
        var panel = Card(); panel.Padding = new Padding(12); panel.Controls.Add(activity); page.Controls.Add(panel);
    }

    private void BuildQuarantine(TabPage page)
    {
        quarantineList.Columns.Add("Date", 180); quarantineList.Columns.Add("Original file", 520); quarantineList.Columns.Add("SHA-256", 400);
        var panel = Card(); panel.Padding = new Padding(12); var restore = Button("Restore selected…", 170); restore.Dock = DockStyle.Bottom; restore.Click += async (_, _) => await RestoreSelectedAsync(); panel.Controls.Add(quarantineList); panel.Controls.Add(restore); page.Controls.Add(panel);
    }

    private void BuildSettings(TabPage page)
    {
        var panel = Card(); panel.Dock = DockStyle.Fill; var text = new Label { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(20), Text = "Configure monitored folders, exclusions, schedule, and optional startup behavior." }; var button = Button("Open settings…", 180); button.Location = new Point(20, 70); button.Click += async (_, _) => await EditSettingsAsync(); panel.Controls.Add(text); panel.Controls.Add(button); page.Controls.Add(panel);
    }

    private void BuildAlerts(TabPage page)
    {
        alertList.Columns.Add("Time", 170); alertList.Columns.Add("Severity", 120); alertList.Columns.Add("File", 400); alertList.Columns.Add("Indicator", 420);
        var panel = Card(); panel.Dock = DockStyle.Fill; var refresh = Button("Refresh alerts", 150); refresh.Dock = DockStyle.Top; refresh.Click += async (_, _) => await RefreshHistoryAsync(); panel.Controls.Add(alertList); panel.Controls.Add(refresh); page.Controls.Add(panel);
    }

    private async Task InitializeAsync()
    {
        settings = await store.LoadSettingsAsync(); editionBadge.Text = "Edition: " + license.Edition?.ToUpperInvariant();
        if (license.Message is not null) AddMessage(license.Message);
        scheduler.Start(settings, license); monitor.Start(settings, license);
        await RefreshHistoryAsync(); await RefreshQuarantineAsync();
    }

    private async Task QuickScanAsync()
    {
        scanCts?.Cancel(); scanCts = new CancellationTokenSource(); status.Text = "Scanning local files…"; AddMessage("Quick scan started; up to 10,000 files in configured folders.");
        try { var count = await scans.ScanFoldersAsync(settings.MonitoredFolders, settings.Exclusions, scanCts.Token); status.Text = $"Scan complete — {count} file(s) processed."; }
        catch (OperationCanceledException) { status.Text = "Scan cancelled."; }
        catch (Exception ex) { status.Text = "Scan failed safely: " + ex.GetType().Name; }
        await RefreshHistoryAsync();
    }
    private async Task ScanFolderAsync(string path)
    {
        status.Text = "Scanning selected folder locally…";
        try { int n = await scans.ScanFoldersAsync(new[] { path }, settings.Exclusions); status.Text = $"Scan complete — {n} file(s)."; }
        catch (Exception ex) { status.Text = "Scan failed safely: " + ex.GetType().Name; }
        await RefreshHistoryAsync();
    }
    private async Task ToggleMonitoringAsync(Button button)
    {
        if (!license.AllowsRealtime) { MessageBox.Show(this, "Real-time monitoring is available only with a valid File Sentinel license.", "Edition feature", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        settings = settings with { RealTimeEnabled = !settings.RealTimeEnabled }; await store.SaveSettingsAsync(settings);
        monitor.Start(settings, license); button.Text = settings.RealTimeEnabled ? "Pause monitoring" : "Start monitoring";
        await store.AppendEventAsync(new(DateTimeOffset.UtcNow, EventKind.Schedule, "", settings.RealTimeEnabled ? "Real-time file monitoring started." : "Real-time file monitoring paused."));
    }
    private async Task EditSettingsAsync()
    {
        using var dialog = new SettingsForm(settings, license);
        if (dialog.ShowDialog(this) != DialogResult.OK || dialog.Result is null) return;
        settings = dialog.Result; await store.SaveSettingsAsync(settings); monitor.Start(settings, license); scheduler.Start(settings, license); await RefreshHistoryAsync();
    }
    private async Task RecheckLicenseAsync()
    {
        try { license = await licenseClient.EnsureValidAsync(); if (!license.IsValid) MessageBox.Show(this, "License could not be verified. Reconnect or reactivate.", "License", MessageBoxButtons.OK); editionBadge.Text = "Edition: " + (license.Edition ?? "inactive").ToUpperInvariant(); monitor.Start(settings, license); scheduler.Start(settings, license); }
        catch { MessageBox.Show(this, "License service unavailable. Local scan/history remain on this PC; premium features require valid license verification.", "License", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
    private async Task CheckUpdatesAsync()
    {
        try { var update = await new UpdateChecker().CheckAsync(); if (update is null) { MessageBox.Show(this, "No published File Sentinel update was found.", "Updates"); return; } if (MessageBox.Show(this, $"File Sentinel release available: {update.Tag}\n\nOpen GitHub release page? Installations are manual; do not run an unverified installer.\n\n{update.Notes[..Math.Min(500, update.Notes.Length)]}", "Updates", MessageBoxButtons.OKCancel, MessageBoxIcon.Information) == DialogResult.OK) OpenUrl(update.Url); }
        catch { MessageBox.Show(this, "GitHub could not be reached. No changes were made.", "Updates", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
    private async Task RestoreSelectedAsync()
    {
        if (!license.AllowsQuarantine) { MessageBox.Show(this, "Quarantine and restore are available in Pro and Ultimate.", "Edition feature"); return; }
        if (quarantineList.SelectedItems.Count == 0) return;
        var item = quarantineList.SelectedItems[0].Tag as QuarantineItem; if (item is null) return;
        using var save = new SaveFileDialog { FileName = Path.GetFileName(item.OriginalPath), InitialDirectory = Path.GetDirectoryName(item.OriginalPath), OverwritePrompt = true };
        if (save.ShowDialog(this) != DialogResult.OK) return;
        try { await quarantine.RestoreAsync(item.Id, save.FileName); await RefreshQuarantineAsync(); await RefreshHistoryAsync(); MessageBox.Show(this, "The file was restored after hash verification. It was not executed.", "Restore complete"); }
        catch (Exception ex) { MessageBox.Show(this, "Restore refused or failed: " + ex.Message, "Restore", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
    private async Task RefreshQuarantineAsync()
    {
        quarantineList.Items.Clear(); foreach (var item in await quarantine.ListAsync()) { var row = new ListViewItem(item.QuarantinedAt.LocalDateTime.ToString("g")); row.SubItems.Add(item.OriginalPath); row.SubItems.Add(item.Sha256); row.Tag = item; quarantineList.Items.Add(row); }
    }
    private async Task RefreshHistoryAsync()
    {
        var events = await store.ReadEventsAsync(); activity.Items.Clear(); foreach (var e in events) { var row = new ListViewItem(e.At.LocalDateTime.ToString("g")); row.SubItems.Add(e.Kind.ToString()); row.SubItems.Add(e.Path); row.SubItems.Add(e.Message); row.Tag = e.Path; activity.Items.Add(row); }
        var alerts = events.Where(x => x.Severity >= FindingSeverity.Review).Take(100).ToArray(); alertList.Items.Clear(); foreach (var a in alerts) { var row = new ListViewItem(a.At.LocalDateTime.ToString("g")); row.SubItems.Add(a.Severity.ToString()); row.SubItems.Add(a.Path); row.SubItems.Add(a.Message); row.Tag = a.Path; alertList.Items.Add(row); }
        output.Clear(); foreach (var a in alerts.Take(5)) output.AppendText($"{a.At.LocalDateTime:HH:mm} · {Path.GetFileName(a.Path)}\r\n{a.Message}\r\n\r\n"); if (alerts.Length == 0) output.Text = "No review indicators in recent history. This is not a safety verdict.";
    }
    private void ShowResult(ScanResult result)
    {
        var high = result.Findings.MaxBy(f => f.Severity)?.Severity ?? FindingSeverity.None;
        if (high < FindingSeverity.Review || IsDisposed || Disposing) return;
        if (InvokeRequired)
        {
            try { BeginInvoke(new Action(() => _ = HandleReviewResultAsync(result, high))); } catch (InvalidOperationException) { }
            return;
        }
        _ = HandleReviewResultAsync(result, high);
    }

    private async Task HandleReviewResultAsync(ScanResult result, FindingSeverity severity)
    {
        if (IsDisposed || Disposing) return;
        await store.AppendEventAsync(new(DateTimeOffset.UtcNow, EventKind.Error, result.Path, string.Join("; ", result.Findings.Select(f => f.Title)), result.Sha256, severity));
        if (!license.AllowsQuarantine) { AddMessage("Review indicator: " + Path.GetFileName(result.Path) + " · quarantine is available in Pro and Ultimate."); await RefreshHistoryAsync(); return; }
        var answer = MessageBox.Show(this, $"Static indicators require review:\n{result.Path}\n\n{string.Join("\n", result.Findings.Select(f => "• " + f.Title + ": " + f.Detail))}\n\nMove the unchanged file to local quarantine? This does not delete or execute it.", "Review indicator", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (answer == DialogResult.Yes) await QuarantineSelectedAsync(result);
        await RefreshHistoryAsync();
    }
    private async Task QuarantineSelectedAsync(ScanResult result)
    {
        try { await quarantine.QuarantineAsync(result); MessageBox.Show(this, "Moved to local quarantine after SHA-256 verification.", "Quarantine"); await RefreshQuarantineAsync(); }
        catch (Exception ex) { MessageBox.Show(this, "Quarantine refused or failed safely: " + ex.Message, "Quarantine", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
    private async void OpenResult(string path) { try { var r = await scanner.ScanAsync(path); ShowResult(r); } catch (Exception ex) { AddMessage("Could not inspect selected path: " + ex.GetType().Name); } }
    private void AddMessage(string text) { if (InvokeRequired) { BeginInvoke(new Action(() => AddMessage(text))); return; } output.AppendText(DateTime.Now.ToString("HH:mm") + " · " + text + Environment.NewLine); }
    private static void OpenUrl(string url) { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); } catch { } }
    private static Panel Card() => new() { Dock = DockStyle.Fill, BackColor = Panel, Padding = new Padding(16), Margin = new Padding(6) };
    private static Panel StatCard(string title, string value) { var p = Card(); p.Controls.Add(new Label { Text = title, ForeColor = Muted, AutoSize = true, Location = new Point(15, 12) }); p.Controls.Add(new Label { Text = value, ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 21, FontStyle.Bold), AutoSize = true, Location = new Point(15, 43) }); return p; }
    private static Button Button(string text, int width) => new() { Text = text, Width = width, Height = 36, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(101, 62, 166), ForeColor = Color.White, Font = new Font("Segoe UI", 9.5F) };
}
