using System.Diagnostics;
using System.Runtime.InteropServices;

namespace BRQMouseStudio;

internal sealed class MainForm : Form
{
    private const int HotkeyId = 0xB701;
    private const int WmHotkey = 0x0312;
    private const int WmHotkeyAction = 1;
    private const uint ModNoRepeat = 0x4000;
    private static readonly Color Background = Color.FromArgb(12, 10, 17);
    private static readonly Color Panel = Color.FromArgb(24, 20, 32);
    private static readonly Color Purple = Color.FromArgb(166, 107, 255);
    private readonly ComboBox actionBox = new();
    private readonly NumericUpDown intervalInput = new();
    private readonly ComboBox unitBox = new();
    private readonly NumericUpDown countInput = new();
    private readonly CheckBox continuous = new();
    private readonly Button startButton = new();
    private readonly Button stopButton = new();
    private readonly Label status = new();
    private readonly Label counter = new();
    private readonly Label hotkeyLabel = new();
    private readonly Button languageButton = new();
    private CancellationTokenSource? runCts;
    private Task? runTask;
    private bool isArabic = true;
    private bool hotkeyRegistered;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    public MainForm()
    {
        Text = "BRQ Mouse Studio";
        MinimumSize = new Size(600, 620);
        Size = new Size(760, 760);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Background;
        ForeColor = Color.WhiteSmoke;
        Font = new Font("Segoe UI", 10F);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        BuildUi();
        ApplyLanguage();
    }

    private void BuildUi()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(28), ColumnCount = 1, RowCount = 7, BackColor = Background };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 90));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 88));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 88));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 118));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Controls.Add(root);

        var header = new Panel { Dock = DockStyle.Fill, BackColor = Background };
        var brand = MakeLabel("BRQ", 22, Purple, true); brand.Location = new Point(0, 5); brand.AutoSize = true;
        var subtitle = MakeLabel("MOUSE STUDIO  /  BETA", 9, Color.Silver, true); subtitle.Location = new Point(68, 19); subtitle.AutoSize = true;
        languageButton.Text = "EN"; StyleButton(languageButton, Panel, Color.White); languageButton.Size = new Size(58, 34); languageButton.Anchor = AnchorStyles.Top | AnchorStyles.Right; languageButton.Location = new Point(Width - 154, 6); languageButton.Click += (_, _) => { isArabic = !isArabic; ApplyLanguage(); };
        header.Controls.AddRange([brand, subtitle, languageButton]); root.Controls.Add(header, 0, 0);

        var intro = new Panel { Dock = DockStyle.Fill, BackColor = Background };
        var title = MakeLabel("", 20, Color.White, true); title.Name = "title"; title.Location = new Point(0, 2); title.AutoSize = true;
        var hint = MakeLabel("", 9, Color.FromArgb(174, 165, 188), false); hint.Name = "hint"; hint.Location = new Point(2, 39); hint.AutoSize = true;
        intro.Controls.AddRange([title, hint]); root.Controls.Add(intro, 0, 1);

        var actionPanel = MakeCard(root, 2, out var actionTitle); actionTitle.Name = "actionTitle";
        actionBox.DropDownStyle = ComboBoxStyle.DropDownList; actionBox.Items.AddRange(["Left Click", "Right Click", "Middle Click", "Scroll Up", "Scroll Down"]); actionBox.SelectedIndex = 0; StyleInput(actionBox); actionBox.Dock = DockStyle.Bottom; actionPanel.Controls.Add(actionBox);

        var intervalPanel = MakeCard(root, 3, out var intervalTitle); intervalTitle.Name = "intervalTitle";
        var intervalRow = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 37, BackColor = Panel, WrapContents = false };
        intervalInput.Minimum = 10; intervalInput.Maximum = 86400000; intervalInput.Value = 100; intervalInput.Width = 150; StyleInput(intervalInput);
        unitBox.Items.AddRange(["Milliseconds", "Seconds"]); unitBox.SelectedIndex = 0; unitBox.DropDownStyle = ComboBoxStyle.DropDownList; unitBox.Width = 180; StyleInput(unitBox);
        intervalRow.Controls.Add(intervalInput); intervalRow.Controls.Add(unitBox); intervalPanel.Controls.Add(intervalRow);

        var countPanel = MakeCard(root, 4, out var countTitle); countTitle.Name = "countTitle";
        countInput.Minimum = 1; countInput.Maximum = 1000000000; countInput.Value = 50; countInput.Width = 150; StyleInput(countInput);
        continuous.ForeColor = Color.WhiteSmoke; continuous.BackColor = Panel; continuous.AutoSize = true; continuous.CheckedChanged += (_, _) => countInput.Enabled = !continuous.Checked;
        var countRow = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 35, WrapContents = false, BackColor = Panel };
        countRow.Controls.Add(countInput); countRow.Controls.Add(continuous); countPanel.Controls.Add(countRow);

        var livePanel = new Panel { Dock = DockStyle.Fill, BackColor = Panel, Padding = new Padding(15, 12, 15, 8) };
        status.AutoSize = true; status.Location = new Point(14, 12); status.Font = new Font(Font, FontStyle.Bold); status.ForeColor = Color.FromArgb(110, 215, 159);
        counter.AutoSize = true; counter.Location = new Point(14, 44); counter.Font = new Font("Segoe UI", 13F, FontStyle.Bold); counter.ForeColor = Color.White;
        hotkeyLabel.AutoSize = true; hotkeyLabel.Anchor = AnchorStyles.Top | AnchorStyles.Right; hotkeyLabel.Location = new Point(Width - 225, 23); hotkeyLabel.ForeColor = Color.FromArgb(184, 171, 208);
        livePanel.Controls.AddRange([status, counter, hotkeyLabel]); root.Controls.Add(livePanel, 0, 5);

        var actions = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(0, 14, 0, 0), BackColor = Background };
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 1)); actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 1));
        StyleButton(startButton, Purple, Color.White); StyleButton(stopButton, Color.FromArgb(63, 37, 50), Color.FromArgb(255, 149, 170));
        startButton.Click += async (_, _) => await StartAsync(); stopButton.Click += (_, _) => StopRun();
        actions.Controls.Add(startButton, 0, 0); actions.Controls.Add(stopButton, 1, 0); root.Controls.Add(actions, 0, 6);

        FormClosing += (_, _) => { runCts?.Cancel(); if (hotkeyRegistered) UnregisterHotKey(Handle, HotkeyId); };
        Shown += (_, _) => { hotkeyRegistered = RegisterHotKey(Handle, HotkeyId, ModNoRepeat, (uint)Keys.F6); if (!hotkeyRegistered) MessageBox.Show(this, isArabic ? "تعذّر تسجيل F6. يمكن استخدام زرّي Start وStop." : "Could not register F6. Use the Start and Stop buttons instead.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information); };
    }

    private Panel MakeCard(TableLayoutPanel root, int row, out Label title)
    {
        var card = new Panel { Dock = DockStyle.Fill, BackColor = Panel, Padding = new Padding(14, 8, 14, 8), Margin = new Padding(0, 0, 0, 8) };
        title = MakeLabel("", 9, Color.FromArgb(177, 166, 193), true); title.Location = new Point(14, 7); title.AutoSize = true; card.Controls.Add(title); root.Controls.Add(card, 0, row); return card;
    }

    private void ApplyLanguage()
    {
        RightToLeft = isArabic ? RightToLeft.Yes : RightToLeft.No;
        RightToLeftLayout = isArabic;
        languageButton.Text = isArabic ? "EN" : "عربي";
        Find("title").Text = isArabic ? "إعداد التكرار" : "Repeat settings";
        Find("hint").Text = isArabic ? "كل شيء محلي. لا يبدأ أي إجراء قبل ضغط Start." : "Runs locally. Nothing starts until you press Start.";
        Find("actionTitle").Text = isArabic ? "إجراء الماوس" : "MOUSE ACTION";
        Find("intervalTitle").Text = isArabic ? "الفاصل بين العمليات" : "INTERVAL BETWEEN ACTIONS";
        Find("countTitle").Text = isArabic ? "عدد التكرارات" : "REPEAT COUNT";
        continuous.Text = isArabic ? "  مستمر حتى الإيقاف" : "  Continue until stopped";
        startButton.Text = isArabic ? "▶   ابدأ" : "▶   START";
        stopButton.Text = isArabic ? "■   إيقاف فوري" : "■   STOP NOW";
        hotkeyLabel.Text = isArabic ? "اختصار عام  ·  F6" : "Global hotkey  ·  F6";
        status.Text = isArabic ? "●  متوقف" : "●  STOPPED";
        UpdateCounter(0);
        unitBox.Items[0] = isArabic ? "مللي ثانية" : "Milliseconds";
        unitBox.Items[1] = isArabic ? "ثانية" : "Seconds";
    }

    private Control Find(string name) => Controls.Find(name, true).First();

    private async Task StartAsync()
    {
        if (runTask is { IsCompleted: false }) return;
        long amount = (long)intervalInput.Value;
        long delayMs = unitBox.SelectedIndex == 1 ? amount * 1000 : amount;
        if (delayMs > int.MaxValue) { MessageBox.Show(this, isArabic ? "الفاصل كبير جدًا." : "The interval is too large.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        var action = (MouseAction)actionBox.SelectedIndex;
        long target = continuous.Checked ? long.MaxValue : (long)countInput.Value;
        runCts = new CancellationTokenSource(); var token = runCts.Token;
        SetRunning(true); UpdateCounter(0);
        runTask = RunLoopAsync(action, target, (int)delayMs, token);
        await runTask;
    }

    private async Task RunLoopAsync(MouseAction action, long target, int delayMs, CancellationToken token)
    {
        long done = 0;
        try
        {
            while (done < target && !token.IsCancellationRequested)
            {
                MouseInput.Execute(action);
                done++;
                UpdateCounter(done);
                if (done < target) await Task.Delay(delayMs, token);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, isArabic ? "تعذّر إرسال إدخال الماوس" : "Mouse input failed", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        finally { SetRunning(false); runCts?.Dispose(); runCts = null; runTask = null; }
    }

    private void StopRun() => runCts?.Cancel();

    private void SetRunning(bool active)
    {
        if (InvokeRequired) { BeginInvoke(() => SetRunning(active)); return; }
        startButton.Enabled = !active; stopButton.Enabled = active;
        status.Text = active ? (isArabic ? "●  يعمل" : "●  RUNNING") : (isArabic ? "●  متوقف" : "●  STOPPED");
        status.ForeColor = active ? Color.FromArgb(255, 193, 92) : Color.FromArgb(110, 215, 159);
    }

    private void UpdateCounter(long count)
    {
        if (InvokeRequired) { BeginInvoke(() => UpdateCounter(count)); return; }
        counter.Text = isArabic ? $"العمليات المنفذة   {count:N0}" : $"Actions completed   {count:N0}";
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmHotkey && m.WParam.ToInt32() == HotkeyId)
        {
            if (runTask is { IsCompleted: false }) StopRun(); else _ = StartAsync();
        }
        base.WndProc(ref m);
    }

    private static Label MakeLabel(string text, float size, Color color, bool bold) => new() { Text = text, Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular), ForeColor = color, BackColor = Color.Transparent };
    private static void StyleInput(Control c) { c.BackColor = Color.FromArgb(35, 30, 46); c.ForeColor = Color.WhiteSmoke; c.Font = new Font("Segoe UI", 10F); if (c is ComboBox cb) cb.FlatStyle = FlatStyle.Flat; }
    private static void StyleButton(Button b, Color back, Color fore) { b.BackColor = back; b.ForeColor = fore; b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderSize = 0; b.Font = new Font("Segoe UI", 10F, FontStyle.Bold); b.Dock = DockStyle.Fill; b.Cursor = Cursors.Hand; }
}
