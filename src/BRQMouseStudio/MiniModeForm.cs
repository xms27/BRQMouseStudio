namespace BRQMouseStudio;

/// <summary>A compact, resizable, draggable controller for the existing main mouse/keyboard engines.</summary>
internal sealed class MiniModeForm : Form
{
    private readonly Func<bool> isRunning;
    private readonly Func<long> completed;
    private readonly Func<bool> isArabic;
    private readonly Action start;
    private readonly Action stop;
    private readonly Action returnToMain;
    private readonly Label state = new();
    private readonly Label counter = new();
    private readonly Button startButton = new();
    private readonly Button stopButton = new();
    private readonly System.Windows.Forms.Timer refresh = new() { Interval = 250 };

    internal MiniModeForm(Func<bool> isRunning, Func<long> completed, Func<bool> isArabic,
        Action start, Action stop, Action returnToMain)
    {
        this.isRunning = isRunning; this.completed = completed; this.isArabic = isArabic;
        this.start = start; this.stop = stop; this.returnToMain = returnToMain;
        Text = "BRQ Mouse Studio · Mini Mode";
        FormBorderStyle = FormBorderStyle.SizableToolWindow;
        MinimumSize = new Size(330, 190); Size = new Size(410, 220);
        StartPosition = FormStartPosition.Manual;
        var area = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 800);
        Location = new Point(Math.Max(area.Left, area.Right - Width - 24), Math.Max(area.Top, area.Bottom - Height - 24));
        TopMost = true; BackColor = Color.FromArgb(14, 11, 19); ForeColor = Color.WhiteSmoke;
        Font = new Font("Segoe UI", 9F);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(14), RowCount = 4, ColumnCount = 1, BackColor = BackColor };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        Controls.Add(root);
        root.Controls.Add(new Label { Text = "BRQ   /   MINI CONTROL", Dock = DockStyle.Fill, ForeColor = Color.FromArgb(196, 157, 255), Font = new Font(Font, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        state.Dock = DockStyle.Fill; state.TextAlign = ContentAlignment.MiddleLeft; state.Font = new Font(Font, FontStyle.Bold); root.Controls.Add(state, 0, 1);
        counter.Dock = DockStyle.Fill; counter.TextAlign = ContentAlignment.MiddleLeft; counter.ForeColor = Color.FromArgb(189, 177, 207); root.Controls.Add(counter, 0, 2);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, FlowDirection = FlowDirection.LeftToRight };
        Style(startButton, Color.FromArgb(129, 79, 202)); Style(stopButton, Color.FromArgb(73, 40, 55));
        startButton.Click += (_, _) => start(); stopButton.Click += (_, _) => stop();
        var main = new Button { AutoSize = true, Height = 34, Text = "Return to studio", FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(30, 24, 40), ForeColor = Color.WhiteSmoke };
        main.Click += (_, _) => returnToMain();
        actions.Controls.AddRange([startButton, stopButton, main]); root.Controls.Add(actions, 0, 3);
        refresh.Tick += (_, _) => UpdateStatus();
        Shown += (_, _) => { refresh.Start(); UpdateStatus(); };
        FormClosed += (_, _) => refresh.Stop();
    }

    private static void Style(Button button, Color color)
    {
        button.AutoSize = true; button.Height = 34; button.FlatStyle = FlatStyle.Flat; button.FlatAppearance.BorderSize = 0;
        button.BackColor = color; button.ForeColor = Color.White; button.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
    }

    private void UpdateStatus()
    {
        bool active = isRunning();
        bool ar = isArabic();
        state.Text = active ? (ar ? "●   قيد التشغيل" : "●   RUNNING") : (ar ? "●   متوقف" : "●   STOPPED");
        state.ForeColor = active ? Color.FromArgb(255, 195, 93) : Color.FromArgb(110, 215, 159);
        counter.Text = ar ? $"العمليات المنفذة   {completed():N0}" : $"Actions completed   {completed():N0}";
        startButton.Text = ar ? "▶  ابدأ" : "▶  Start";
        stopButton.Text = ar ? "■  إيقاف" : "■  Stop";
        startButton.Enabled = !active; stopButton.Enabled = active;
    }
}
