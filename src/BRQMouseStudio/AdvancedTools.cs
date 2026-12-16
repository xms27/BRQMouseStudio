using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace BRQMouseStudio;

internal static class AdvancedTools
{
    private static ScreenToolForm? screenDialog;
    private static MacroToolForm? macroDialog;
    internal static bool HasActiveOperation => screenDialog?.IsActive == true || macroDialog?.IsActive == true;
    internal static void StopAll() { screenDialog?.StopCurrent(); macroDialog?.StopCurrent(); }
    internal static void ShowScreen(IWin32Window owner) { using var form = new ScreenToolForm(); screenDialog = form; try { form.ShowDialog(owner); } finally { screenDialog = null; } }
    internal static void ShowMacro(IWin32Window owner) { using var form = new MacroToolForm(); macroDialog = form; try { form.ShowDialog(owner); } finally { macroDialog = null; } }
}

internal sealed class ScreenToolForm : Form
{
    private readonly ComboBox displays = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 280 };
    private readonly ComboBox action = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120 };
    private readonly NumericUpDown delay = new() { Minimum = 0, Maximum = 86400000, Value = 0, Width = 120 };
    private readonly PictureBox preview = new() { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.FromArgb(24, 20, 32) };
    private readonly ListBox points = new() { Dock = DockStyle.Fill };
    private readonly NumericUpDown repeatCount = new() { Minimum = 1, Maximum = 1000000, Value = 1, Width = 90 };
    private readonly CheckBox repeatContinuously = new() { Text = "Continuous", AutoSize = true };
    private readonly List<ScreenActions.TargetPoint> targets = [];
    private ScreenActions.ScreenCapture? capture;
    private CancellationTokenSource? runCts;
    private bool running;
    internal bool IsActive => running;
    internal void StopCurrent() => runCts?.Cancel();

    internal ScreenToolForm()
    {
        Text = "BRQ Mouse Studio — Screen Actions"; MinimumSize = new Size(780, 560); Size = new Size(1000, 700); StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(12, 10, 17); ForeColor = Color.WhiteSmoke; Font = new Font("Segoe UI", 10);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(14), ColumnCount = 2, RowCount = 3, BackColor = BackColor };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 72)); root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 28));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48)); Controls.Add(root);
        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        displays.Items.AddRange(ScreenActions.EnumerateScreens().Select(s => new DisplayItem(s.DeviceName, $"{s.DeviceName} — {s.Bounds.Width}×{s.Bounds.Height} @ {s.DpiX} DPI")).Cast<object>().ToArray()); if (displays.Items.Count > 0) displays.SelectedIndex = 0;
        action.Items.AddRange(["Left click", "Right click", "Middle click"]); action.SelectedIndex = 0;
        var snap = Button("Capture display", (_, _) => CaptureDisplay());
        toolbar.Controls.AddRange([displays, snap, new Label { Text = "Point action", AutoSize = true, Padding = new Padding(8, 8, 0, 0) }, action, new Label { Text = "Delay ms", AutoSize = true, Padding = new Padding(8, 8, 0, 0) }, delay]);
        root.Controls.Add(toolbar, 0, 0); root.SetColumnSpan(toolbar, 2);
        root.Controls.Add(preview, 0, 1); preview.MouseClick += AddPointFromPreview;
        root.Controls.Add(points, 1, 1);
        var edit = new FlowLayoutPanel { Dock = DockStyle.Fill };
        edit.Controls.Add(Button("Remove selected", (_, _) => RemoveSelected())); edit.Controls.Add(Button("Move up", (_, _) => MoveSelected(-1))); edit.Controls.Add(Button("Move down", (_, _) => MoveSelected(1)));
        edit.Controls.Add(new Label { Text = "Passes", AutoSize = true, Padding = new Padding(4, 9, 0, 0) }); edit.Controls.Add(repeatCount); edit.Controls.Add(repeatContinuously);
        edit.Controls.Add(Button("Preview points", (_, _) => ShowPoints())); edit.Controls.Add(Button("Start", async (_, _) => await RunPointsAsync())); edit.Controls.Add(Button("Stop / F6", (_, _) => runCts?.Cancel()));
        root.Controls.Add(edit, 0, 2); root.SetColumnSpan(edit, 2);
        FormClosing += (_, _) => { runCts?.Cancel(); capture?.Image.Dispose(); };
        CaptureDisplay();
    }

    private void CaptureDisplay()
    {
        if (displays.SelectedItem is not DisplayItem item) return;
        try { var next = ScreenActions.CaptureScreen(item.Name); preview.Image = null; capture?.Image.Dispose(); capture = next; preview.Image = next.Image; Text = $"Screen Actions — {item.Name} · {next.DesktopBounds.Width}×{next.DesktopBounds.Height}"; }
        catch (Exception e) { MessageBox.Show(this, e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
    private void AddPointFromPreview(object? sender, MouseEventArgs e)
    {
        if (capture is null || preview.Image is null || e.Button != MouseButtons.Left) return;
        var img = preview.Image; double scale = Math.Min((double)preview.ClientSize.Width / img.Width, (double)preview.ClientSize.Height / img.Height);
        int w = (int)Math.Round(img.Width * scale), h = (int)Math.Round(img.Height * scale); int ox = (preview.ClientSize.Width - w) / 2, oy = (preview.ClientSize.Height - h) / 2;
        int x = (int)((e.X - ox) / scale), y = (int)((e.Y - oy) / scale);
        if (e.X < ox || e.Y < oy || e.X >= ox + w || e.Y >= oy + h) return;
        var kind = action.SelectedIndex switch { 1 => ScreenActions.ClickAction.Right, 2 => ScreenActions.ClickAction.Middle, _ => ScreenActions.ClickAction.Left };
        var target = ScreenActions.CreatePointFromPreviewClick(capture, new Point(x, y), kind, (int)delay.Value); targets.Add(target);
        points.Items.Add($"{targets.Count}. {kind}  X:{x} Y:{y}  Delay:{delay.Value}ms");
    }
    private void RemoveSelected() { int i = points.SelectedIndex; if (i < 0) return; points.Items.RemoveAt(i); targets.RemoveAt(i); Renumber(); }
    private void MoveSelected(int d) { int i = points.SelectedIndex, j = i + d; if (i < 0 || j < 0 || j >= targets.Count) return; (targets[i], targets[j]) = (targets[j], targets[i]); var text = points.Items[i]; points.Items.RemoveAt(i); points.Items.Insert(j, text); points.SelectedIndex = j; Renumber(); }
    private void Renumber() { for (int i = 0; i < points.Items.Count; i++) { var t = targets[i]; points.Items[i] = $"{i + 1}. {t.Action}  {t.RelativeX:P0},{t.RelativeY:P0}  Delay:{t.DelayMilliseconds}ms"; } }
    private void ShowPoints() { MessageBox.Show(this, targets.Count == 0 ? "No target points yet." : string.Join(Environment.NewLine, targets.Select((p, i) => $"{i + 1}: {p.ScreenDeviceName} {p.RelativeX:P1},{p.RelativeY:P1} {p.Action}")), "Target point preview", MessageBoxButtons.OK, MessageBoxIcon.Information); }
    private async Task RunPointsAsync()
    {
        if (running) return; if (targets.Count == 0) { MessageBox.Show(this, "Add points by clicking the captured display preview first."); return; }
        running = true; runCts = new CancellationTokenSource(); var token = runCts.Token;
        try { int pass = 0; var snapshot = targets.ToArray(); while (repeatContinuously.Checked || pass < repeatCount.Value) { foreach (var point in snapshot) { token.ThrowIfCancellationRequested(); await Task.Run(() => ScreenActions.Execute(point, token), token); } pass++; } }
        catch (OperationCanceledException) { }
        catch (Exception e) { MessageBox.Show(this, e.Message, "Screen action stopped safely", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        finally { runCts.Dispose(); runCts = null; running = false; }
    }
    private static Button Button(string text, EventHandler click) { var b = new Button { Text = text, AutoSize = true, Height = 36, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(63, 42, 91), ForeColor = Color.White }; b.Click += click; return b; }
    private sealed record DisplayItem(string Name, string Label) { public override string ToString() => Label; }
}

internal sealed class MacroToolForm : Form
{
    private readonly MacroEngine engine = new();
    private readonly ListBox eventList = new() { Dock = DockStyle.Fill, BackColor = Color.FromArgb(24, 20, 32), ForeColor = Color.WhiteSmoke };
    private readonly NumericUpDown count = new() { Minimum = 1, Maximum = 1000000, Value = 1, Width = 100 };
    private readonly CheckBox continuous = new() { Text = "Continuous", AutoSize = true };
    private readonly Label status = new() { AutoSize = true, ForeColor = Color.MediumAquamarine };
    private CancellationTokenSource? playback;
    private bool recording;
    internal bool IsActive => recording || playback is not null;
    internal void StopCurrent() { if (recording) StopRecording(); playback?.Cancel(); }

    internal MacroToolForm()
    {
        Text = "BRQ Mouse Studio — Macro Recorder"; MinimumSize = new Size(720, 520); Size = new Size(850, 620); StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(12, 10, 17); ForeColor = Color.WhiteSmoke; Font = new Font("Segoe UI", 10);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(14), ColumnCount = 1, RowCount = 3, BackColor = BackColor };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 76)); Controls.Add(root);
        var controls = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        controls.Controls.Add(MakeButton("Start recording", async (_, _) => await StartRecordingAsync())); controls.Controls.Add(MakeButton("Stop recording", (_, _) => StopRecording())); controls.Controls.Add(status);
        root.Controls.Add(controls, 0, 0); root.Controls.Add(eventList, 0, 1);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        actions.Controls.Add(count); actions.Controls.Add(continuous); actions.Controls.Add(MakeButton("Play", async (_, _) => await PlayAsync())); actions.Controls.Add(MakeButton("Stop / F6", (_, _) => playback?.Cancel()));
        actions.Controls.Add(MakeButton("Delete selected", (_, _) => DeleteSelected())); actions.Controls.Add(MakeButton("Move up", (_, _) => MoveSelectedEvent(-1))); actions.Controls.Add(MakeButton("Save", (_, _) => Save())); actions.Controls.Add(MakeButton("Load", (_, _) => LoadMacroDialog()));
        root.Controls.Add(actions, 0, 2);
        FormClosing += (_, _) => { StopRecording(); playback?.Cancel(); };
        FormClosed += (_, _) => engine.Dispose();
    }
    private async Task StartRecordingAsync()
    {
        if (recording) return;
        var answer = MessageBox.Show(this, "Recording installs temporary global input hooks and may capture sensitive keystrokes. Avoid passwords, private data, and protected apps. Events stay in memory until you explicitly save. Start recording now?", "Visible macro recording — privacy warning", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (answer != DialogResult.Yes) return;
        try { engine.StartRecording(); recording = true; status.Text = "RECORDING — F6 in main window stops automation; click Stop here to end recording."; RefreshEvents(); await Task.CompletedTask; }
        catch (Exception ex) { recording = false; MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
    private void StopRecording() { if (!recording) return; engine.StopRecording(); recording = false; status.Text = "Stopped · events remain local in memory"; RefreshEvents(); }
    private async Task PlayAsync()
    {
        if (recording) { StopRecording(); }
        if (engine.Events.Count == 0) { MessageBox.Show(this, "Record or load a macro first."); return; }
        playback = new CancellationTokenSource(); try { status.Text = "PLAYING"; await engine.PlayAsync((int)count.Value, continuous.Checked, playback.Token); }
        catch (OperationCanceledException) { } catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        finally { playback.Dispose(); playback = null; status.Text = "Stopped"; }
    }
    private void RefreshEvents() { eventList.Items.Clear(); foreach (var e in engine.Events) eventList.Items.Add($"+{e.DelayMs,5}ms  {e.Type,-7}  {e.Code}  ({e.X},{e.Y})"); }
    private void DeleteSelected() { int i = eventList.SelectedIndex; if (i < 0) return; var items = engine.Events.ToList(); items.RemoveAt(i); Replace(items); }
    private void MoveSelectedEvent(int d) { int i = eventList.SelectedIndex, j = i + d; var items = engine.Events.ToList(); if (i < 0 || j < 0 || j >= items.Count) return; (items[i], items[j]) = (items[j], items[i]); Replace(items); eventList.SelectedIndex = j; }
    private void Replace(List<MacroEvent> events) { engine.ReplaceEvents(events); RefreshEvents(); }
    private void Save() { using var d = new SaveFileDialog { Filter = "BRQ Macro (*.brqmacro.json)|*.brqmacro.json", FileName = "macro.brqmacro.json" }; if (d.ShowDialog(this) == DialogResult.OK) try { engine.ExportJson(d.FileName); } catch (Exception e) { MessageBox.Show(this, e.Message); } }
    private void LoadMacroDialog() { using var d = new OpenFileDialog { Filter = "BRQ Macro (*.brqmacro.json)|*.brqmacro.json" }; if (d.ShowDialog(this) == DialogResult.OK) try { engine.ImportJson(d.FileName); RefreshEvents(); } catch (Exception e) { MessageBox.Show(this, e.Message); } }
    private static Button MakeButton(string text, EventHandler click) { var b = new Button { Text = text, AutoSize = true, Height = 36, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(63, 42, 91), ForeColor = Color.White }; b.Click += click; return b; }
}
