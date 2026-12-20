using System.Diagnostics;
using System.Runtime.InteropServices;

namespace BRQMouseStudio;

internal sealed class MainForm : Form
{
    private const string AppVersion = "0.6.0";
    private const int HotkeyId = 0xB701;
    private const int WmHotkey = 0x0312;
    private const uint ModNoRepeat = 0x4000;
    private static readonly Color Background = Color.FromArgb(8, 7, 16);
    private static readonly Color Panel = Color.FromArgb(19, 15, 36);
    private static readonly Color Purple = Color.FromArgb(145, 50, 255);
    private static readonly Color BorderPurple = Color.FromArgb(93, 34, 165);

    private readonly TabControl tabs = new();
    private readonly TabPage dashboardPage = new();
    private readonly TabPage mousePage = new();
    private readonly TabPage keyboardPage = new();
    private readonly TabPage screenPage = new();
    private readonly TabPage macroPage = new();
    private readonly ComboBox actionBox = new();
    private readonly NumericUpDown intervalInput = new();
    private readonly NumericUpDown batchSizeInput = new();
    private readonly ComboBox unitBox = new();
    private readonly NumericUpDown countInput = new();
    private readonly CheckBox continuous = new();
    private readonly Button startButton = new();
    private readonly Button stopButton = new();
    private readonly Label status = new();
    private readonly Label counter = new();
    private readonly Label hotkeyLabel = new();
    private readonly Button languageButton = new();
    private readonly Button pauseButton = new();
    private readonly Button resumeButton = new();
    private readonly Button keyPauseButton = new();
    private readonly Button keyResumeButton = new();

    private readonly ComboBox keyBox = new();
    private readonly ComboBox keyModeBox = new();
    private readonly NumericUpDown keyIntervalInput = new();
    private readonly NumericUpDown keyDurationInput = new();
    private readonly NumericUpDown keyCountInput = new();
    private readonly CheckBox keyContinuous = new();
    private readonly ListBox keySequence = new();
    private readonly Button addKeyButton = new();
    private readonly Button removeKeyButton = new();
    private readonly Button moveKeyUpButton = new();
    private readonly Button moveKeyDownButton = new();
    private readonly Button clearSequenceButton = new();
    private readonly Button keyStartButton = new();
    private readonly Button keyStopButton = new();
    private readonly Label keyStatus = new();
    private readonly Label keyCounter = new();
    private readonly Label keyHint = new();
    private readonly Button miniModeButton = new();
    private readonly InteractiveMouseSelector mouseSelector = new();
    private MiniModeForm? miniMode;
    private readonly Label runtimeLabel = new();
    private readonly Label keyRuntimeLabel = new();
    private readonly Stopwatch runClock = new();
    private readonly System.Windows.Forms.Timer runtimeTimer = new() { Interval = 1000 };
    private readonly List<Button> navigationButtons = [];
    private readonly Dictionary<string, Button> soonButtons = new();
    private Label shellTitle = new();
    private Label shellSubtitle = new();
    private Panel sidebar = new();

    private CancellationTokenSource? runCts;
    private Task? runTask;
    private bool isArabic = true;
    private bool hotkeyRegistered;
    private bool runActive;
    private bool runPaused;
    private TaskCompletionSource? pauseSource;
    private bool isClosing;
    private long completed;
    private long activeTarget;
    private int estimatedStepMs;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    public MainForm()
    {
        Text = "BRQ Mouse Studio";
        MinimumSize = new Size(1060, 760);
        Size = new Size(1480, 980);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Background;
        ForeColor = Color.WhiteSmoke;
        Font = new Font("Segoe UI", 10F);
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        BuildUi();
        ApplyLanguage();
        LoadPreferences();
    }

    private void BuildUi()
    {
        runtimeTimer.Tick += (_, _) => UpdateRuntimeLabels();
        tabs.Dock = DockStyle.Fill;
        tabs.Appearance = TabAppearance.FlatButtons;
        tabs.SizeMode = TabSizeMode.Fixed;
        tabs.ItemSize = new Size(1, 1);
        tabs.Padding = new Point(0, 0);
        tabs.BackColor = Background;
        mousePage.BackColor = Background;
        keyboardPage.BackColor = Background;
        tabs.TabPages.AddRange([dashboardPage, mousePage, keyboardPage, screenPage, macroPage]);
        BuildAppShell();

        BuildDashboard();
        BuildMousePage();
        BuildKeyboardPage();
        BuildAdvancedEntryPage(screenPage, "نقاط الشاشة", "Screen Points", "اختر الشاشة يدويًا وأضف نقاط النقر بنفسك.", () => AdvancedTools.ShowScreen(this));
        BuildAdvancedEntryPage(macroPage, "مسجل الماكرو", "Macro Recorder", "التسجيل يدوي وبموافقتك؛ أوقفه لتحرير الخطوات وحفظها.", () => AdvancedTools.ShowMacro(this));
        tabs.SelectedTab = dashboardPage;

        FormClosing += (_, _) =>
        {
            SavePreferences();
            isClosing = true;
            runCts?.Cancel();
            KeyboardInput.ReleaseAll();
            if (hotkeyRegistered) UnregisterHotKey(Handle, HotkeyId);
        };
        Shown += (_, _) =>
        {
            hotkeyRegistered = RegisterHotKey(Handle, HotkeyId, ModNoRepeat, (uint)Keys.F6);
            if (!hotkeyRegistered)
                MessageBox.Show(this, isArabic ? "تعذّر تسجيل F6. استخدم زرّي البدء والإيقاف." : "Could not register F6. Use the Start and Stop buttons instead.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        };
        Resize += (_, _) => { if (WindowState != FormWindowState.Minimized) Invalidate(true); };
    }

    private void BuildAppShell()
    {
        var shell = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Background, ColumnCount = 2, RowCount = 2, Padding = new Padding(10) };
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 238)); shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 70)); shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Controls.Add(shell);

        var header = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(12, 9, 24), Padding = new Padding(18, 10, 18, 8) };
        header.Paint += (_, e) => { using var pen = new Pen(BorderPurple); e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1); };
        var logo = MakeLabel("BRQ", 26, Purple, true); logo.Location = new Point(5, 7); logo.AutoSize = true;
        var wordmark = MakeLabel("MOUSE STUDIO", 9, Color.FromArgb(195, 176, 228), true); wordmark.Location = new Point(80, 24); wordmark.AutoSize = true;
        shellTitle = MakeLabel("BRQ Mouse Studio", 12, Color.White, true); shellTitle.AutoSize = true;
        shellSubtitle = MakeLabel("Windows automation studio  ·  0.6.0", 8, Color.FromArgb(164, 149, 190), false); shellSubtitle.AutoSize = true;
        languageButton.Text = "EN"; StyleButton(languageButton, Panel, Color.White); languageButton.Dock = DockStyle.None; languageButton.Size = new Size(64, 34); languageButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        miniModeButton.Text = "Mini"; StyleButton(miniModeButton, Panel, Color.White); miniModeButton.Dock = DockStyle.None; miniModeButton.Size = new Size(76, 34); miniModeButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        header.SizeChanged += (_, _) => { languageButton.Location = new Point(header.ClientSize.Width - 84, 12); miniModeButton.Location = new Point(header.ClientSize.Width - 170, 12); shellTitle.Location = new Point(250, 13); shellSubtitle.Location = new Point(250, 38); };
        languageButton.Location = new Point(0, 12); miniModeButton.Location = new Point(0, 12);
        miniModeButton.Click += (_, _) => ShowMiniMode();
        languageButton.Click += (_, _) => { isArabic = !isArabic; ApplyLanguage(); };
        header.Controls.AddRange([logo, wordmark, shellTitle, shellSubtitle, languageButton, miniModeButton]);
        shell.Controls.Add(header, 0, 0); shell.SetColumnSpan(header, 2);

        sidebar = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(13, 10, 26), Padding = new Padding(12, 16, 12, 12), AutoScroll = true };
        sidebar.Paint += (_, e) => { using var pen = new Pen(Color.FromArgb(40, 31, 65)); e.Graphics.DrawLine(pen, sidebar.Width - 1, 0, sidebar.Width - 1, sidebar.Height); };
        shell.Controls.Add(sidebar, 0, 1);
        tabs.Margin = new Padding(8, 8, 3, 3);
        shell.Controls.Add(tabs, 1, 1);
        BuildSidebar();
    }

    private void BuildSidebar()
    {
        sidebar.Controls.Clear(); navigationButtons.Clear(); soonButtons.Clear();
        var flow = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 680, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = false, BackColor = Color.Transparent };
        sidebar.Controls.Add(flow);
        AddNav(flow, "home", "⌂", "Home", "الرئيسية", dashboardPage);
        AddNav(flow, "mouse", "◉", "Mouse Macro", "أتمتة الماوس", mousePage);
        AddNav(flow, "keyboard", "⌨", "Keyboard Macro", "أتمتة لوحة المفاتيح", keyboardPage);
        AddNav(flow, "scroll", "↕", "Scroll Macro", "تمرير العجلة", mousePage, 3);
        AddNav(flow, "screen", "⌖", "Screen Points", "نقاط الشاشة", screenPage);
        AddNav(flow, "recorder", "◷", "Macro Recorder", "مسجل الماكرو", macroPage);
        AddLicenseNav(flow);
        AddSoonNav(flow, "monitor", "▣", "Screen Monitor", "مراقبة الشاشة");
        AddSoonNav(flow, "smart", "✧", "Smart Macros", "الماكرو الذكي");
        AddSoonNav(flow, "settings", "⚙", "Settings", "الإعدادات");
        AddSoonNav(flow, "about", "ⓘ", "About", "حول البرنامج");

        var footer = new Panel { Dock = DockStyle.Bottom, Height = 64, BackColor = Color.FromArgb(28, 12, 58), Padding = new Padding(12) };
        footer.Paint += (_, e) => { using var pen = new Pen(BorderPurple); e.Graphics.DrawRectangle(pen, 0, 0, footer.Width - 1, footer.Height - 1); };
        var footerLabel = MakeLabel("BRQ  ·  0.6.0", 9, Color.FromArgb(207, 187, 235), true); footerLabel.Dock = DockStyle.Fill; footerLabel.TextAlign = ContentAlignment.MiddleCenter;
        footer.Controls.Add(footerLabel); sidebar.Controls.Add(footer);
    }

    private void AddNav(FlowLayoutPanel flow, string key, string icon, string en, string ar, TabPage page, int actionIndex = -1)
    {
        var button = new Button { Tag = key, Text = "", Width = 208, Height = 43, Margin = new Padding(0, 0, 0, 7), TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(13, 0, 6, 0) };
        StyleButton(button, Panel, Color.FromArgb(224, 216, 241)); button.Dock = DockStyle.None; button.FlatAppearance.BorderSize = 1; button.FlatAppearance.BorderColor = Color.FromArgb(45, 34, 72);
        button.Text = isArabic ? $"{icon}    {ar}" : $"{icon}    {en}";
        button.Click += (_, _) => { tabs.SelectedTab = page; if (actionIndex >= 0) actionBox.SelectedIndex = actionIndex; UpdateNavigationSelection(); };
        navigationButtons.Add(button); flow.Controls.Add(button);
    }

    private void AddLicenseNav(FlowLayoutPanel flow)
    {
        var button = new Button { Tag = "license", Width = 208, Height = 43, Margin = new Padding(0, 0, 0, 7), TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(13, 0, 6, 0) };
        StyleButton(button, Panel, Color.FromArgb(224, 216, 241)); button.Dock = DockStyle.None; button.FlatAppearance.BorderSize = 1; button.FlatAppearance.BorderColor = Color.FromArgb(45, 34, 72);
        button.Text = isArabic ? "◇    الترخيص" : "◇    License";
        button.Click += (_, _) => { using var dialog = new LicenseActivationForm(isArabic); dialog.ShowDialog(this); };
        navigationButtons.Add(button); flow.Controls.Add(button);
    }

    private void AddSoonNav(FlowLayoutPanel flow, string key, string icon, string en, string ar)
    {
        var button = new Button { Tag = key, Width = 208, Height = 43, Margin = new Padding(0, 0, 0, 7), TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(13, 0, 6, 0), Enabled = false };
        StyleButton(button, Color.FromArgb(17, 13, 32), Color.FromArgb(129, 116, 154)); button.Dock = DockStyle.None; button.FlatAppearance.BorderSize = 1; button.FlatAppearance.BorderColor = Color.FromArgb(38, 29, 59);
        button.Text = isArabic ? $"{icon}    {ar}   ·   قريبًا" : $"{icon}    {en}   ·   Coming soon";
        button.Cursor = Cursors.Default; button.AccessibleDescription = isArabic ? "قريبًا؛ هذه الميزة غير متاحة بعد" : "Coming soon; this feature is not available yet";
        soonButtons[key] = button; flow.Controls.Add(button);
    }

    private void UpdateNavigationSelection()
    {
        foreach (var button in navigationButtons)
        {
            bool selected = button.Tag?.ToString() switch
            {
                "home" => tabs.SelectedTab == dashboardPage,
                "mouse" => tabs.SelectedTab == mousePage && actionBox.SelectedIndex != 3,
                "scroll" => tabs.SelectedTab == mousePage && actionBox.SelectedIndex == 3,
                "keyboard" => tabs.SelectedTab == keyboardPage,
                "screen" => tabs.SelectedTab == screenPage,
                "recorder" => tabs.SelectedTab == macroPage,
                _ => false
            };
            button.BackColor = selected ? Color.FromArgb(63, 18, 130) : Panel;
            button.FlatAppearance.BorderColor = selected ? Purple : Color.FromArgb(45, 34, 72);
        }
    }

    private void UpdateSidebarLanguage()
    {
        foreach (var button in navigationButtons)
        {
            string key = button.Tag?.ToString() ?? "";
            string label = key switch
            {
                "home" => isArabic ? "الرئيسية" : "Home",
                "mouse" => isArabic ? "أتمتة الماوس" : "Mouse Macro",
                "keyboard" => isArabic ? "أتمتة لوحة المفاتيح" : "Keyboard Macro",
                "scroll" => isArabic ? "تمرير العجلة" : "Scroll Macro",
                "screen" => isArabic ? "نقاط الشاشة" : "Screen Points",
                "recorder" => isArabic ? "مسجل الماكرو" : "Macro Recorder",
                _ => isArabic ? "الترخيص" : "License"
            };
            string icon = key switch { "home" => "⌂", "mouse" => "◉", "keyboard" => "⌨", "scroll" => "↕", "screen" => "⌖", "recorder" => "◷", _ => "◇" };
            button.Text = $"{icon}    {label}";
        }
        foreach (var pair in soonButtons)
        {
            var (icon, en, ar) = pair.Key switch
            {
                "monitor" => ("▣", "Screen Monitor", "مراقبة الشاشة"),
                "smart" => ("✧", "Smart Macros", "الماكرو الذكي"),
                "settings" => ("⚙", "Settings", "الإعدادات"),
                _ => ("ⓘ", "About", "حول البرنامج")
            };
            pair.Value.Text = isArabic ? $"{icon}    {ar}   ·   قريبًا" : $"{icon}    {en}   ·   Coming soon";
            pair.Value.AccessibleDescription = isArabic ? "قريبًا؛ هذه الميزة غير متاحة بعد" : "Coming soon; this feature is not available yet";
        }
        UpdateNavigationSelection();
    }

    private void BuildDashboard()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Background, Padding = new Padding(24), ColumnCount = 2, RowCount = 4 };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 108)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 82));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 50)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        dashboardPage.Controls.Add(root);

        var welcome = new Panel { Dock = DockStyle.Fill, BackColor = Background };
        var title = MakeLabel(isArabic ? "مرحبًا بك في BRQ Mouse Studio" : "Welcome to BRQ Mouse Studio", 24, Color.White, true); title.Name = "dashboardTitle"; title.Location = new Point(0, 6); title.AutoSize = true;
        var sub = MakeLabel(isArabic ? "أدوات أتمتة Windows · تحكم واضح وتشغيل بإذنك" : "Windows automation tools · clear control, on your terms", 10, Color.FromArgb(190, 174, 215), false); sub.Name = "dashboardSubtitle"; sub.Location = new Point(2, 54); sub.AutoSize = true;
        welcome.Controls.AddRange([title, sub]); root.Controls.Add(welcome, 0, 0); root.SetColumnSpan(welcome, 2);

        var stats = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, BackColor = Background };
        int statIndex = 0;
        foreach (var (value, label) in new[] { ("07", isArabic ? "أدوات متاحة" : "Available tools"), ("04", isArabic ? "قريبًا" : "Coming soon"), ("F6", isArabic ? "اختصار عام" : "Global hotkey"), (AppVersion, isArabic ? "الإصدار" : "Version") })
        {
            var card = new Panel { Width = 220, Height = 66, Margin = new Padding(0, 0, 12, 0), BackColor = Panel, Padding = new Padding(12, 6, 12, 6) };
            card.Paint += (_, e) => { using var pen = new Pen(Color.FromArgb(48, 34, 79)); e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1); };
            var big = MakeLabel(value, 16, Purple, true); big.Name = $"dashboardStatValue{statIndex}"; big.Location = new Point(10, 8); big.AutoSize = true;
            var small = MakeLabel(label, 8, Color.FromArgb(184, 171, 208), false); small.Name = $"dashboardStatLabel{statIndex}"; small.Location = new Point(74, 20); small.AutoSize = true;
            card.Controls.AddRange([big, small]); stats.Controls.Add(card);
            statIndex++;
        }
        stats.SizeChanged += (_, _) =>
        {
            int cardWidth = Math.Max(150, (stats.ClientSize.Width - 36) / 4);
            foreach (Control card in stats.Controls) card.Width = Math.Min(220, cardWidth);
        };
        root.Controls.Add(stats, 0, 1); root.SetColumnSpan(stats, 2);

        AddDashboardCard(root, 0, 2, "mouse", "◉", "أتمتة الماوس", "Mouse Macro", "اختيار نوع النقرة وضبط العدد والفاصل والتشغيل", "Choose click type, count, interval and run", mousePage);
        AddDashboardCard(root, 1, 2, "keyboard", "⌨", "أتمتة لوحة المفاتيح", "Keyboard Macro", "تكرار المفاتيح أو تشغيل تسلسل تختاره", "Repeat keys or run a sequence you choose", keyboardPage);
        AddDashboardCard(root, 0, 3, "screen", "⌖", "نقاط الشاشة", "Screen Points", "اختر مواضع النقر يدويًا وبموافقتك", "Select screen click points manually", screenPage);
        AddDashboardCard(root, 1, 3, "recorder", "◷", "مسجل الماكرو", "Macro Recorder", "سجل بإذن صريح ثم حرر واحفظ محليًا", "Record with consent, then edit and save locally", macroPage);
    }

    private void AddDashboardCard(TableLayoutPanel root, int column, int row, string key, string icon, string arTitle, string enTitle, string arBody, string enBody, TabPage page)
    {
        var card = new Panel { Dock = DockStyle.Fill, BackColor = Panel, Padding = new Padding(18), Margin = new Padding(6) };
        card.Paint += (_, e) => { using var pen = new Pen(BorderPurple); e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1); };
        var mark = MakeLabel(icon, 22, Purple, true); mark.Location = new Point(16, 14); mark.AutoSize = true;
        var title = MakeLabel(isArabic ? arTitle : enTitle, 15, Color.White, true); title.Name = $"dashboard_{key}_title"; title.Location = new Point(60, 18); title.AutoSize = true;
        var body = MakeLabel(isArabic ? arBody : enBody, 9, Color.FromArgb(184, 171, 208), false); body.Name = $"dashboard_{key}_body"; body.Location = new Point(18, 66); body.AutoSize = true;
        var open = new Button { Name = $"dashboard_{key}_open", Text = isArabic ? "فتح الأداة  →" : "Open tool  →", Width = 150, Height = 36, Location = new Point(18, 104) };
        StyleButton(open, Purple, Color.White); open.Dock = DockStyle.None;
        open.Click += (_, _) => { tabs.SelectedTab = page; UpdateNavigationSelection(); };
        card.Controls.AddRange([mark, title, body, open]); root.Controls.Add(card, column, row);
    }

    private void UpdateDashboardLanguage()
    {
        Find("dashboardTitle").Text = isArabic ? "مرحبًا بك في BRQ Mouse Studio" : "Welcome to BRQ Mouse Studio";
        Find("dashboardSubtitle").Text = isArabic ? "أدوات أتمتة Windows · تحكم واضح وتشغيل بإذنك" : "Windows automation tools · clear control, on your terms";
        string[] labels = isArabic
            ? ["أدوات متاحة", "قريبًا", "اختصار عام", "الإصدار"]
            : ["Available tools", "Coming soon", "Global hotkey", "Version"];
        for (int i = 0; i < labels.Length; i++) Find($"dashboardStatLabel{i}").Text = labels[i];
        Find("dashboardStatValue3").Text = AppVersion;
        var cards = new (string Key, string ArTitle, string EnTitle, string ArBody, string EnBody)[]
        {
            ("mouse", "أتمتة الماوس", "Mouse Macro", "اختيار نوع النقرة وضبط العدد والفاصل والتشغيل", "Choose click type, count, interval and run"),
            ("keyboard", "أتمتة لوحة المفاتيح", "Keyboard Macro", "تكرار المفاتيح أو تشغيل تسلسل تختاره", "Repeat keys or run a sequence you choose"),
            ("screen", "نقاط الشاشة", "Screen Points", "اختر مواضع النقر يدويًا وبموافقتك", "Select screen click points manually"),
            ("recorder", "مسجل الماكرو", "Macro Recorder", "سجل بإذن صريح ثم حرر واحفظ محليًا", "Record with consent, then edit and save locally")
        };
        foreach (var card in cards)
        {
            Find($"dashboard_{card.Key}_title").Text = isArabic ? card.ArTitle : card.EnTitle;
            Find($"dashboard_{card.Key}_body").Text = isArabic ? card.ArBody : card.EnBody;
            Find($"dashboard_{card.Key}_open").Text = isArabic ? "فتح الأداة  →" : "Open tool  →";
        }
    }

    private void BuildMousePage()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(28), ColumnCount = 1, RowCount = 7, BackColor = Background };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 90));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 160));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 88));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 118));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        mousePage.Controls.Add(root);

        var header = new Panel { Dock = DockStyle.Fill, BackColor = Background };
        var brand = MakeLabel("BRQ", 22, Purple, true); brand.Location = new Point(0, 5); brand.AutoSize = true;
        var subtitle = MakeLabel("MOUSE STUDIO  /  0.6.0", 9, Color.Silver, true); subtitle.Location = new Point(68, 19); subtitle.AutoSize = true;
        header.Controls.AddRange([brand, subtitle]); root.Controls.Add(header, 0, 0);

        var intro = new Panel { Dock = DockStyle.Fill, BackColor = Background };
        var title = MakeLabel("", 20, Color.White, true); title.Name = "title"; title.Location = new Point(0, 2); title.AutoSize = true;
        var hint = MakeLabel("", 9, Color.FromArgb(174, 165, 188), false); hint.Name = "hint"; hint.Location = new Point(2, 39); hint.AutoSize = true;
        intro.Controls.AddRange([title, hint]); root.Controls.Add(intro, 0, 1);

        var actionPanel = MakeCard(root, 2, out var actionTitle); actionTitle.Name = "actionTitle";
        actionBox.DropDownStyle = ComboBoxStyle.DropDownList; actionBox.Items.AddRange(["Left Click", "Right Click", "Middle Click", "Scroll Up", "Scroll Down"]); actionBox.SelectedIndex = 0; StyleInput(actionBox); actionBox.Dock = DockStyle.Bottom; actionBox.Height = 28;
        mouseSelector.Location = new Point(14, 28); mouseSelector.Height = 84; mouseSelector.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        actionPanel.SizeChanged += (_, _) => mouseSelector.Width = Math.Max(300, actionPanel.ClientSize.Width - 28);
        mouseSelector.SelectionChanged += index => { if (actionBox.SelectedIndex != index) actionBox.SelectedIndex = index; };
        actionBox.SelectedIndexChanged += (_, _) => mouseSelector.SetSelectedIndex(actionBox.SelectedIndex);
        actionPanel.Controls.Add(actionBox); actionPanel.Controls.Add(mouseSelector);

        var intervalPanel = MakeCard(root, 3, out var intervalTitle); intervalTitle.Name = "intervalTitle";
        var intervalRow = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 37, BackColor = Panel, WrapContents = false };
        intervalInput.Minimum = 10; intervalInput.Maximum = 86400000; intervalInput.Value = 10; intervalInput.Width = 150; StyleInput(intervalInput);
        unitBox.Items.AddRange(["Milliseconds", "Seconds"]); unitBox.SelectedIndex = 0; unitBox.DropDownStyle = ComboBoxStyle.DropDownList; unitBox.Width = 180; StyleInput(unitBox);
        intervalRow.Controls.Add(intervalInput); intervalRow.Controls.Add(unitBox); intervalPanel.Controls.Add(intervalRow);

        var countPanel = MakeCard(root, 4, out var countTitle); countTitle.Name = "countTitle";
        countInput.Minimum = 1; countInput.Maximum = 1000000000; countInput.Value = 50; countInput.Width = 115; StyleInput(countInput);
        var totalCountLabel = MakeLabel("", 9, Color.FromArgb(177, 166, 193), true); totalCountLabel.Name = "totalCountLabel"; totalCountLabel.AutoSize = true; totalCountLabel.Margin = new Padding(3, 9, 3, 0);
        var batchSizeLabel = MakeLabel("", 9, Color.FromArgb(177, 166, 193), true); batchSizeLabel.Name = "batchSizeLabel"; batchSizeLabel.AutoSize = true; batchSizeLabel.Margin = new Padding(8, 9, 3, 0);
        batchSizeInput.Minimum = 1; batchSizeInput.Maximum = 100; batchSizeInput.Value = 100; batchSizeInput.Width = 72; StyleInput(batchSizeInput);
        continuous.ForeColor = Color.WhiteSmoke; continuous.BackColor = Panel; continuous.AutoSize = true; continuous.CheckedChanged += (_, _) => countInput.Enabled = !continuous.Checked;
        var countRow = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 35, WrapContents = false, BackColor = Panel };
        countRow.Controls.Add(totalCountLabel); countRow.Controls.Add(countInput); countRow.Controls.Add(batchSizeLabel); countRow.Controls.Add(batchSizeInput); countRow.Controls.Add(continuous); countPanel.Controls.Add(countRow);

        var livePanel = new Panel { Dock = DockStyle.Fill, BackColor = Panel, Padding = new Padding(15, 12, 15, 8) };
        status.AutoSize = true; status.Location = new Point(14, 12); status.Font = new Font(Font, FontStyle.Bold); status.ForeColor = Color.FromArgb(110, 215, 159);
        counter.AutoSize = true; counter.Location = new Point(14, 44); counter.Font = new Font("Segoe UI", 13F, FontStyle.Bold); counter.ForeColor = Color.White;
        runtimeLabel.AutoSize = true; runtimeLabel.Location = new Point(14, 77); runtimeLabel.ForeColor = Color.FromArgb(184, 171, 208);
        hotkeyLabel.AutoSize = true; hotkeyLabel.Anchor = AnchorStyles.Top | AnchorStyles.Right; hotkeyLabel.Location = new Point(Width - 225, 23); hotkeyLabel.ForeColor = Color.FromArgb(184, 171, 208);
        livePanel.Controls.AddRange([status, counter, runtimeLabel, hotkeyLabel]); root.Controls.Add(livePanel, 0, 5);

        var actions = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, Padding = new Padding(0, 14, 0, 0), BackColor = Background };
        for (int i = 0; i < 4; i++) actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        StyleButton(startButton, Purple, Color.White); StyleButton(stopButton, Color.FromArgb(63, 37, 50), Color.FromArgb(255, 149, 170));
        StyleButton(pauseButton, Panel, Color.White); StyleButton(resumeButton, Panel, Color.White);
        startButton.Click += async (_, _) => await StartMouseAsync(); stopButton.Click += (_, _) => StopRun();
        pauseButton.Click += (_, _) => PauseRun(); resumeButton.Click += (_, _) => ResumeRun();
        actions.Controls.Add(startButton, 0, 0); actions.Controls.Add(pauseButton, 1, 0); actions.Controls.Add(resumeButton, 2, 0); actions.Controls.Add(stopButton, 3, 0); root.Controls.Add(actions, 0, 6);
    }

    private void BuildKeyboardPage()
    {
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(24), ColumnCount = 1, RowCount = 9, BackColor = Background };
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 188));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 78));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
        keyboardPage.Controls.Add(grid);

        var header = new Panel { Dock = DockStyle.Fill, BackColor = Background };
        var title = MakeLabel("", 20, Color.White, true); title.Name = "keyboardTitle"; title.Location = new Point(0, 4); title.AutoSize = true;
        header.Controls.Add(title); grid.Controls.Add(header, 0, 0);
        keyHint.Name = "keyboardHint"; keyHint.Dock = DockStyle.Fill; keyHint.ForeColor = Color.FromArgb(174, 165, 188); keyHint.TextAlign = ContentAlignment.MiddleLeft; grid.Controls.Add(keyHint, 0, 1);

        var choicePanel = MakeKeyboardCard();
        var choiceRow = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 36, WrapContents = false, BackColor = Panel, Padding = new Padding(2) };
        keyBox.DropDownStyle = ComboBoxStyle.DropDownList; keyBox.Width = 170; StyleInput(keyBox); PopulateKeys();
        keyModeBox.DropDownStyle = ComboBoxStyle.DropDownList; keyModeBox.Width = 210; StyleInput(keyModeBox);
        choiceRow.Controls.Add(keyBox); choiceRow.Controls.Add(keyModeBox);
        var visibleKeys = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, WrapContents = true, BackColor = Panel, Padding = new Padding(2) };
        foreach (var choice in keyBox.Items.Cast<KeyChoice>())
        {
            var keyButton = new Button { Text = choice.Name, Width = Math.Clamp(24 + choice.Name.Length * 7, 38, 88), Height = 28, Margin = new Padding(2), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(37, 31, 49), ForeColor = Color.WhiteSmoke, AccessibleName = $"Select key {choice.Name}" };
            keyButton.FlatAppearance.BorderColor = Color.FromArgb(73, 61, 91);
            keyButton.Click += (_, _) => keyBox.SelectedItem = choice;
            visibleKeys.Controls.Add(keyButton);
        }
        choicePanel.Controls.Add(visibleKeys); choicePanel.Controls.Add(choiceRow); grid.Controls.Add(choicePanel, 0, 2);

        var timingPanel = MakeKeyboardCard();
        var timingRow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = Panel, Padding = new Padding(2) };
        var durationLabel = MakeLabel("", 9, Color.FromArgb(177, 166, 193), true); durationLabel.Name = "durationLabel"; durationLabel.AutoSize = true; durationLabel.Margin = new Padding(5, 9, 4, 0);
        keyDurationInput.Minimum = 10; keyDurationInput.Maximum = 600000; keyDurationInput.Value = 40; keyDurationInput.Width = 100; StyleInput(keyDurationInput);
        var intervalLabel = MakeLabel("", 9, Color.FromArgb(177, 166, 193), true); intervalLabel.Name = "keyIntervalLabel"; intervalLabel.AutoSize = true; intervalLabel.Margin = new Padding(10, 9, 4, 0);
        keyIntervalInput.Minimum = 10; keyIntervalInput.Maximum = 86400000; keyIntervalInput.Value = 100; keyIntervalInput.Width = 100; StyleInput(keyIntervalInput);
        timingRow.Controls.Add(durationLabel); timingRow.Controls.Add(keyDurationInput); timingRow.Controls.Add(intervalLabel); timingRow.Controls.Add(keyIntervalInput); timingPanel.Controls.Add(timingRow); grid.Controls.Add(timingPanel, 0, 3);

        var countPanel = MakeKeyboardCard();
        var countRow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = Panel, Padding = new Padding(2) };
        var countLabel = MakeLabel("", 9, Color.FromArgb(177, 166, 193), true); countLabel.Name = "keyCountLabel"; countLabel.AutoSize = true; countLabel.Margin = new Padding(5, 9, 5, 0);
        keyCountInput.Minimum = 1; keyCountInput.Maximum = 1000000000; keyCountInput.Value = 10; keyCountInput.Width = 130; StyleInput(keyCountInput);
        keyContinuous.AutoSize = true; keyContinuous.ForeColor = Color.WhiteSmoke; keyContinuous.BackColor = Panel;
        keyContinuous.CheckedChanged += (_, _) => keyCountInput.Enabled = !keyContinuous.Checked;
        countRow.Controls.Add(countLabel); countRow.Controls.Add(keyCountInput); countRow.Controls.Add(keyContinuous); countPanel.Controls.Add(countRow); grid.Controls.Add(countPanel, 0, 4);

        var seqTitle = MakeLabel("", 9, Color.FromArgb(177, 166, 193), true); seqTitle.Name = "sequenceTitle"; seqTitle.Dock = DockStyle.Fill; seqTitle.TextAlign = ContentAlignment.MiddleLeft; grid.Controls.Add(seqTitle, 0, 5);
        keySequence.Dock = DockStyle.Fill; keySequence.BackColor = Panel; keySequence.ForeColor = Color.WhiteSmoke; keySequence.BorderStyle = BorderStyle.None; keySequence.Font = new Font("Segoe UI", 11F); grid.Controls.Add(keySequence, 0, 6);

        var editRow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = Background };
        foreach (var button in new[] { addKeyButton, removeKeyButton, moveKeyUpButton, moveKeyDownButton, clearSequenceButton })
        {
            StyleButton(button, Panel, Color.WhiteSmoke); button.Dock = DockStyle.None; button.Height = 38; button.Width = 92; editRow.Controls.Add(button);
        }
        addKeyButton.Click += (_, _) => { if (keyBox.SelectedItem is KeyChoice choice) keySequence.Items.Add(choice); };
        removeKeyButton.Click += (_, _) => { if (keySequence.SelectedIndex >= 0) keySequence.Items.RemoveAt(keySequence.SelectedIndex); };
        moveKeyUpButton.Click += (_, _) => MoveSequenceItem(-1);
        moveKeyDownButton.Click += (_, _) => MoveSequenceItem(1);
        clearSequenceButton.Click += (_, _) => keySequence.Items.Clear();
        grid.Controls.Add(editRow, 0, 7);

        var footer = new Panel { Dock = DockStyle.Fill, BackColor = Background };
        keyStatus.AutoSize = true; keyStatus.Location = new Point(2, 5); keyStatus.Font = new Font(Font, FontStyle.Bold); keyStatus.ForeColor = Color.FromArgb(110, 215, 159);
        keyCounter.AutoSize = true; keyCounter.Location = new Point(2, 30); keyCounter.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        keyRuntimeLabel.AutoSize = true; keyRuntimeLabel.Location = new Point(2, 55); keyRuntimeLabel.ForeColor = Color.FromArgb(184, 171, 208);
        StyleButton(keyStartButton, Purple, Color.White); keyStartButton.Dock = DockStyle.None; keyStartButton.Size = new Size(138, 42); keyStartButton.Anchor = AnchorStyles.Top | AnchorStyles.Right; keyStartButton.Location = new Point(Math.Max(0, Width - 450), 5);
        StyleButton(keyStopButton, Color.FromArgb(63, 37, 50), Color.FromArgb(255, 149, 170)); keyStopButton.Dock = DockStyle.None; keyStopButton.Size = new Size(138, 42); keyStopButton.Anchor = AnchorStyles.Top | AnchorStyles.Right; keyStopButton.Location = new Point(Math.Max(0, Width - 150), 50);
        StyleButton(keyPauseButton, Panel, Color.White); keyPauseButton.Dock = DockStyle.None; keyPauseButton.Size = new Size(138, 42); keyPauseButton.Anchor = AnchorStyles.Top | AnchorStyles.Right; keyPauseButton.Location = new Point(Math.Max(0, Width - 300), 5);
        StyleButton(keyResumeButton, Panel, Color.White); keyResumeButton.Dock = DockStyle.None; keyResumeButton.Size = new Size(138, 42); keyResumeButton.Anchor = AnchorStyles.Top | AnchorStyles.Right; keyResumeButton.Location = new Point(Math.Max(0, Width - 300), 50);
        keyPauseButton.Click += (_, _) => PauseRun(); keyResumeButton.Click += (_, _) => ResumeRun();
        keyStartButton.Click += async (_, _) => await StartKeyboardAsync(); keyStopButton.Click += (_, _) => StopRun();
        footer.Controls.AddRange([keyStatus, keyCounter, keyRuntimeLabel, keyStartButton, keyPauseButton, keyResumeButton, keyStopButton]); grid.Controls.Add(footer, 0, 8);
    }

    private Panel MakeKeyboardCard() => new() { Dock = DockStyle.Fill, BackColor = Panel, Padding = new Padding(12, 14, 12, 10), Margin = new Padding(0, 0, 0, 6) };

    private void PopulateKeys()
    {
        var keys = new List<KeyChoice>();
        for (int value = (int)Keys.A; value <= (int)Keys.Z; value++)
        { var key = (Keys)value; keys.Add(new KeyChoice(key.ToString(), key)); }
        for (int value = (int)Keys.D0; value <= (int)Keys.D9; value++)
        { var key = (Keys)value; keys.Add(new KeyChoice(((int)key - (int)Keys.D0).ToString(), key)); }
        for (int value = (int)Keys.F1; value <= (int)Keys.F12; value++)
        { var key = (Keys)value; keys.Add(new KeyChoice(key.ToString(), key)); }
        keys.AddRange([
            new("Space", Keys.Space), new("Enter", Keys.Enter), new("Tab", Keys.Tab),
            new("Shift", Keys.ShiftKey), new("Ctrl", Keys.ControlKey), new("Alt", Keys.Menu),
            new("Esc", Keys.Escape), new("Backspace", Keys.Back), new("Delete", Keys.Delete),
            new("Home", Keys.Home), new("End", Keys.End), new("Page Up", Keys.PageUp), new("Page Down", Keys.PageDown),
            new("Left Arrow", Keys.Left), new("Right Arrow", Keys.Right), new("Up Arrow", Keys.Up), new("Down Arrow", Keys.Down),
            new("Insert", Keys.Insert), new("Caps Lock", Keys.CapsLock), new("Num Lock", Keys.NumLock),
            new("Numpad 0", Keys.NumPad0), new("Numpad 1", Keys.NumPad1), new("Numpad 2", Keys.NumPad2), new("Numpad 3", Keys.NumPad3),
            new("Numpad 4", Keys.NumPad4), new("Numpad 5", Keys.NumPad5), new("Numpad 6", Keys.NumPad6), new("Numpad 7", Keys.NumPad7),
            new("Numpad 8", Keys.NumPad8), new("Numpad 9", Keys.NumPad9)
        ]);
        keyBox.Items.AddRange(keys.Cast<object>().ToArray());
        keyBox.SelectedIndex = 0;
    }

    private void LoadPreferences()
    {
        var p = AppPreferences.Load(); if (p is null || p.Version != 1) return;
        actionBox.SelectedIndex = Math.Clamp(p.MouseAction, 0, Math.Max(0, actionBox.Items.Count - 1));
        intervalInput.Value = Math.Clamp(p.MouseInterval, intervalInput.Minimum, intervalInput.Maximum);
        unitBox.SelectedIndex = Math.Clamp(p.MouseUnit, 0, Math.Max(0, unitBox.Items.Count - 1));
        batchSizeInput.Value = Math.Clamp(p.MouseBatchSize, batchSizeInput.Minimum, batchSizeInput.Maximum);
        countInput.Value = Math.Clamp(p.MouseCount, countInput.Minimum, countInput.Maximum); continuous.Checked = p.MouseContinuous;
        keyModeBox.SelectedIndex = Math.Clamp(p.KeyMode, 0, Math.Max(0, keyModeBox.Items.Count - 1));
        keyIntervalInput.Value = Math.Clamp(p.KeyInterval, keyIntervalInput.Minimum, keyIntervalInput.Maximum);
        keyDurationInput.Value = Math.Clamp(p.KeyDuration, keyDurationInput.Minimum, keyDurationInput.Maximum);
        keyCountInput.Value = Math.Clamp(p.KeyCount, keyCountInput.Minimum, keyCountInput.Maximum); keyContinuous.Checked = p.KeyContinuous;
        var key = keyBox.Items.Cast<KeyChoice>().FirstOrDefault(k => (int)k.Key == p.KeyCode); if (key is not null) keyBox.SelectedItem = key;
        keySequence.Items.Clear(); foreach (int code in p.KeySequence.Take(256)) { var item = keyBox.Items.Cast<KeyChoice>().FirstOrDefault(k => (int)k.Key == code); if (item is not null) keySequence.Items.Add(item); }
        isArabic = p.Arabic; ApplyLanguage();
    }

    private void SavePreferences()
    {
        if (Disposing || IsDisposed) return;
        var p = new AppPreferences
        {
            MouseAction = Math.Max(0, actionBox.SelectedIndex), MouseInterval = intervalInput.Value, MouseUnit = Math.Max(0, unitBox.SelectedIndex),
            MouseCount = countInput.Value, MouseBatchSize = (int)batchSizeInput.Value, MouseContinuous = continuous.Checked, KeyMode = Math.Max(0, keyModeBox.SelectedIndex),
            KeyCode = (int)((keyBox.SelectedItem as KeyChoice)?.Key ?? Keys.None), KeyInterval = keyIntervalInput.Value,
            KeyDuration = keyDurationInput.Value, KeyCount = keyCountInput.Value,
            KeyContinuous = keyContinuous.Checked, KeySequence = keySequence.Items.Cast<KeyChoice>().Select(k => (int)k.Key).Take(256).ToList(), Arabic = isArabic
        };
        try { p.Save(); } catch (IOException) { }
    }

    private void MoveSequenceItem(int direction)
    {
        int index = keySequence.SelectedIndex;
        int target = index + direction;
        if (index < 0 || target < 0 || target >= keySequence.Items.Count) return;
        var item = keySequence.Items[index];
        keySequence.Items.RemoveAt(index); keySequence.Items.Insert(target, item); keySequence.SelectedIndex = target;
    }

    private void ApplyLanguage()
    {
        RightToLeft = isArabic ? RightToLeft.Yes : RightToLeft.No;
        RightToLeftLayout = isArabic;
        mousePage.Text = isArabic ? "أتمتة الماوس" : "Mouse Automation";
        keyboardPage.Text = isArabic ? "أتمتة لوحة المفاتيح" : "Keyboard Automation";
        screenPage.Text = isArabic ? "إجراءات الشاشة" : "Screen Actions";
        macroPage.Text = isArabic ? "تسجيل الماكرو" : "Macro Recorder";
        languageButton.Text = isArabic ? "EN" : "عربي";
        miniModeButton.Text = isArabic ? "مصغّر" : "Mini";
        shellTitle.Text = isArabic ? "استوديو BRQ Mouse" : "BRQ Mouse Studio";
        shellSubtitle.Text = isArabic ? $"أتمتة Windows  ·  {AppVersion}" : $"Windows automation studio  ·  {AppVersion}";
        UpdateSidebarLanguage();
        UpdateDashboardLanguage();
        Find("title").Text = isArabic ? "إعداد تكرار الماوس" : "Mouse repeat settings";
        Find("hint").Text = isArabic ? "تنبيه: الدفعات الكبيرة قد تُجهد التطبيق المستهدف؛ الإيقاف بعد الدفعة بـ F6 أو الزر." : "Large bursts may strain the target app; F6 or Stop halts after the current burst.";
        Find("actionTitle").Text = isArabic ? "إجراء الماوس" : "MOUSE ACTION";
        Find("intervalTitle").Text = isArabic ? "الفاصل بين العمليات" : "INTERVAL BETWEEN ACTIONS";
        Find("countTitle").Text = isArabic ? "إعداد التكرار" : "REPEAT SETTINGS";
        Find("totalCountLabel").Text = isArabic ? "الإجمالي" : "total";
        Find("batchSizeLabel").Text = isArabic ? "لكل دفعة" : "per burst";
        continuous.Text = isArabic ? "  مستمر حتى الإيقاف" : "  Continue until stopped";
        startButton.Text = isArabic ? "▶   ابدأ" : "▶   START";
        stopButton.Text = isArabic ? "■   إيقاف" : "■   STOP";
        hotkeyLabel.Text = isArabic ? "اختصار عام  ·  F6" : "Global hotkey  ·  F6";
        UpdateStatus(); UpdateCounter(completed);
        unitBox.Items[0] = isArabic ? "مللي ثانية" : "Milliseconds";
        unitBox.Items[1] = isArabic ? "ثانية" : "Seconds";

        Find("keyboardTitle").Text = isArabic ? "أتمتة لوحة المفاتيح" : "Keyboard automation";
        keyHint.Text = isArabic ? "اختر مفتاحًا أو كوّن تسلسلًا. لا تُرسل أي ضغطة قبل التشغيل الصريح." : "Choose a key or build a sequence. No key is sent until you explicitly start.";
        Find("durationLabel").Text = isArabic ? "مدة الضغطة (ms)" : "Press duration (ms)";
        Find("keyIntervalLabel").Text = isArabic ? "الفاصل (ms)" : "Interval (ms)";
        Find("keyCountLabel").Text = isArabic ? "عدد المرات" : "Repeat count";
        int previousMode = Math.Max(0, keyModeBox.SelectedIndex);
        keyModeBox.Items.Clear(); keyModeBox.Items.AddRange(isArabic ? new object[] { "تكرار مفتاح", "ضغط مستمر", "تسلسل مفاتيح" } : new object[] { "Repeat key", "Hold key", "Key sequence" });
        keyModeBox.SelectedIndex = Math.Min(previousMode, keyModeBox.Items.Count - 1);
        Find("sequenceTitle").Text = isArabic ? "تسلسل المفاتيح (أضف، رتّب، أو احذف)" : "KEY SEQUENCE (ADD, REORDER OR REMOVE)";
        addKeyButton.Text = isArabic ? "+ إضافة" : "+ Add key";
        removeKeyButton.Text = isArabic ? "حذف" : "Remove";
        moveKeyUpButton.Text = isArabic ? "↑ أعلى" : "↑ Up";
        moveKeyDownButton.Text = isArabic ? "↓ أسفل" : "↓ Down";
        clearSequenceButton.Text = isArabic ? "مسح الكل" : "Clear all";
        keyContinuous.Text = isArabic ? "  تكرار مستمر" : "  Repeat continuously";
        keyStartButton.Text = isArabic ? "▶   ابدأ لوحة المفاتيح" : "▶   START KEYS";
        keyStopButton.Text = isArabic ? "■   إيقاف طارئ" : "■   EMERGENCY STOP";
        pauseButton.Text = keyPauseButton.Text = isArabic ? "Ⅱ   إيقاف مؤقت" : "Ⅱ   PAUSE";
        resumeButton.Text = keyResumeButton.Text = isArabic ? "▶   استئناف" : "▶   RESUME";
        keyCountInput.Enabled = !keyContinuous.Checked;
        UpdateKeyStatus(); SetRunControlState();
    }

    private Control Find(string name) => Controls.Find(name, true).First();

    private async Task StartMouseAsync()
    {
        if (IsRunning) return;
        if (!TryGetMouseDelay(out int delayMs)) return;
        var action = (MouseAction)actionBox.SelectedIndex;
        int batchSize = (int)batchSizeInput.Value;
        long target = continuous.Checked ? long.MaxValue : (long)countInput.Value;
        activeTarget = target; estimatedStepMs = Math.Max(1, (delayMs + batchSize - 1) / batchSize);
        await RunExclusiveAsync(async token =>
        {
            long done = 0;
            while (done < target && !token.IsCancellationRequested)
            {
                await WaitIfPausedAsync(token);
                int currentBatch = (int)Math.Min(batchSize, target - done);
                MouseInput.ExecuteBatch(action, currentBatch);
                done += currentBatch;
                UpdateProgress(done);
                if (done < target) await Task.Delay(delayMs, token);
            }
        });
    }

    private async Task StartKeyboardAsync()
    {
        if (IsRunning) return;
        var mode = keyModeBox.SelectedIndex;
        var selected = keyBox.SelectedItem as KeyChoice;
        var sequence = keySequence.Items.Cast<KeyChoice>().ToArray();
        if (mode == 2 && sequence.Length == 0)
        {
            MessageBox.Show(this, isArabic ? "أضف مفتاحًا واحدًا على الأقل إلى التسلسل." : "Add at least one key to the sequence.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (mode != 2 && selected is null) return;
        var key = selected?.Key ?? Keys.None;
        int interval = Math.Max(10, (int)keyIntervalInput.Value);
        int holdDuration = (int)keyDurationInput.Value;
        long target = keyContinuous.Checked ? long.MaxValue : (long)keyCountInput.Value;
        activeTarget = mode == 2 && !keyContinuous.Checked ? target * sequence.Length : mode == 1 ? 1 : target;
        estimatedStepMs = Math.Max(10, interval + holdDuration);
        await RunExclusiveAsync(async token =>
        {
            long done = 0;
            if (mode == 1)
            {
                KeyboardInput.KeyDown(key);
                try { await Task.Delay(holdDuration, token); }
                finally { KeyboardInput.KeyUp(key); }
                UpdateProgress(1);
                return;
            }
            if (mode == 2)
            {
                for (long cycle = 0; cycle < target && !token.IsCancellationRequested; cycle++)
                {
                    foreach (var item in sequence)
                    {
                        token.ThrowIfCancellationRequested();
                        await WaitIfPausedAsync(token);
                        await PressKeyAsync(item.Key, holdDuration, token);
                        UpdateProgress(++done);
                        await Task.Delay(interval, token);
                    }
                }
                return;
            }
            while (done < target && !token.IsCancellationRequested)
            {
                await WaitIfPausedAsync(token);
                await PressKeyAsync(key, holdDuration, token);
                UpdateProgress(++done);
                if (done < target) await Task.Delay(interval, token);
            }
        });
    }

    private async Task PressKeyAsync(Keys key, int durationMs, CancellationToken token)
    {
        KeyboardInput.KeyDown(key);
        try { await Task.Delay(durationMs, token); }
        finally { KeyboardInput.KeyUp(key); }
    }

    private bool TryGetMouseDelay(out int delayMs)
    {
        long amount = (long)intervalInput.Value;
        long milliseconds = unitBox.SelectedIndex == 1 ? amount * 1000 : amount;
        if (milliseconds > int.MaxValue)
        {
            MessageBox.Show(this, isArabic ? "الفاصل كبير جدًا." : "The interval is too large.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            delayMs = 0;
            return false;
        }
        delayMs = (int)milliseconds;
        return true;
    }

    private bool IsRunning => runActive;

    private void ShowMiniMode()
    {
        if (miniMode is { IsDisposed: false }) { if (!miniMode.Visible) miniMode.Show(this); miniMode.Activate(); return; }
        miniMode = new MiniModeForm(() => IsRunning, () => completed, () => isArabic,
            StartCurrentAutomation, StopRun, ReturnToMainWindow);
        miniMode.Show(this);
    }

    private void StartCurrentAutomation()
    {
        if (tabs.SelectedTab == mousePage) _ = StartMouseAsync();
        else if (tabs.SelectedTab == keyboardPage) _ = StartKeyboardAsync();
        else MessageBox.Show(this, isArabic ? "Mini Mode يشغّل أتمتة الماوس أو لوحة المفاتيح المحددة في النافذة الرئيسية." : "Mini Mode starts the mouse or keyboard tool selected in the main window.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void ReturnToMainWindow()
    {
        Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
        if (miniMode is { IsDisposed: false }) miniMode.Hide();
    }

    private async Task RunExclusiveAsync(Func<CancellationToken, Task> operation)
    {
        if (IsRunning || isClosing) return;
        runActive = true;
        runPaused = false;
        pauseSource = null;
        runCts = new CancellationTokenSource();
        var token = runCts.Token;
        completed = 0;
        runClock.Restart(); runtimeTimer.Start();
        SetRunning(true); UpdateProgress(0);
        runTask = ExecuteAndCleanupAsync(operation, token);
        await runTask;
    }

    private async Task ExecuteAndCleanupAsync(Func<CancellationToken, Task> operation, CancellationToken token)
    {
        try { await operation(token); }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, isArabic ? "تعذّر تنفيذ العملية" : "Automation failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            KeyboardInput.ReleaseAll();
            runPaused = false; pauseSource?.TrySetResult(); pauseSource = null;
            runClock.Stop(); runtimeTimer.Stop();
            runCts?.Dispose(); runCts = null; runTask = null; runActive = false;
            SetRunning(false);
        }
    }

    private void StopRun()
    {
        runCts?.Cancel();
        ResumeRun();
        KeyboardInput.ReleaseAll();
        AdvancedTools.StopAll();
    }

    private async Task WaitIfPausedAsync(CancellationToken token)
    {
        if (!runPaused || pauseSource is null) return;
        await pauseSource.Task.WaitAsync(token);
    }

    private void PauseRun()
    {
        if (!IsRunning || runPaused) return;
        runPaused = true;
        runClock.Stop();
        pauseSource = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        UpdateStatus(); UpdateKeyStatus(); SetRunControlState();
    }

    private void ResumeRun()
    {
        if (!runPaused) return;
        runPaused = false;
        runClock.Start();
        pauseSource?.TrySetResult(); pauseSource = null;
        UpdateStatus(); UpdateKeyStatus(); SetRunControlState();
    }

    private void SetRunning(bool active)
    {
        if (isClosing || IsDisposed || Disposing) return;
        if (InvokeRequired) { BeginInvoke(() => SetRunning(active)); return; }
        SetRunControlState();
        status.ForeColor = active ? Color.FromArgb(255, 193, 92) : Color.FromArgb(110, 215, 159);
        keyStatus.ForeColor = status.ForeColor;
        UpdateStatus(); UpdateKeyStatus();
    }

    private void SetRunControlState()
    {
        bool active = IsRunning;
        startButton.Enabled = keyStartButton.Enabled = !active;
        stopButton.Enabled = keyStopButton.Enabled = active;
        pauseButton.Enabled = keyPauseButton.Enabled = active && !runPaused;
        resumeButton.Enabled = keyResumeButton.Enabled = active && runPaused;
    }

    private void UpdateProgress(long count)
    {
        if (isClosing || IsDisposed || Disposing) return;
        if (InvokeRequired) { BeginInvoke(() => UpdateProgress(count)); return; }
        completed = count;
        UpdateCounter(count);
        keyCounter.Text = isArabic ? $"الضغطات المنفذة   {count:N0}" : $"Key presses completed   {count:N0}";
        UpdateRuntimeLabels();
    }

    private void UpdateCounter(long count)
    {
        if (isClosing || IsDisposed || Disposing) return;
        if (InvokeRequired) { BeginInvoke(() => UpdateCounter(count)); return; }
        counter.Text = isArabic ? $"العمليات المنفذة   {count:N0}" : $"Actions completed   {count:N0}";
    }

    private void UpdateRuntimeLabels()
    {
        var elapsed = runClock.Elapsed;
        string elapsedText = $"{(int)elapsed.TotalHours:00}:{elapsed.Minutes:00}:{elapsed.Seconds:00}";
        double remainingMs = Math.Min((double)Math.Max(0, activeTarget - completed) * Math.Max(estimatedStepMs, 1), TimeSpan.MaxValue.TotalMilliseconds);
        string remaining = activeTarget == long.MaxValue
            ? (isArabic ? "متبقي: مستمر" : "Remaining: continuous")
            : $"{(isArabic ? "متبقي تقريبًا: " : "Approx. remaining: ")}{TimeSpan.FromMilliseconds(remainingMs).ToString(@"d\.hh\:mm\:ss")}";
        string label = isArabic ? $"المنقضي: {elapsedText}  ·  {remaining}" : $"Elapsed: {elapsedText}  ·  {remaining}";
        runtimeLabel.Text = label; keyRuntimeLabel.Text = label;
    }

    private void UpdateStatus()
    {
        bool active = IsRunning;
        status.Text = runPaused ? (isArabic ? "Ⅱ  متوقف مؤقتًا" : "Ⅱ  PAUSED") : active ? (isArabic ? "●  يعمل" : "●  RUNNING") : (isArabic ? "●  متوقف" : "●  STOPPED");
    }

    private void UpdateKeyStatus()
    {
        bool active = IsRunning;
        keyStatus.Text = runPaused ? (isArabic ? "Ⅱ  متوقف مؤقتًا" : "Ⅱ  PAUSED") : active ? (isArabic ? "●  يعمل" : "●  RUNNING") : (isArabic ? "●  متوقف" : "●  STOPPED");
    }

    private void BuildAdvancedEntryPage(TabPage page, string arabicTitle, string englishTitle, string arabicHint, Action open)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(28), RowCount = 4, ColumnCount = 1, BackColor = Background };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 60)); layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 64)); layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var title = MakeLabel(isArabic ? arabicTitle : englishTitle, 20, Color.White, true); title.Dock = DockStyle.Fill; title.TextAlign = ContentAlignment.MiddleLeft;
        var hint = MakeLabel(isArabic ? arabicHint : "Run this tool only when you explicitly choose to open it.", 10, Color.FromArgb(174, 165, 188), false); hint.Dock = DockStyle.Fill; hint.AutoSize = false;
        var button = new Button { Text = isArabic ? "فتح" : englishTitle, Dock = DockStyle.Fill, Height = 48 }; StyleButton(button, Purple, Color.White); button.Click += (_, _) => open();
        layout.Controls.Add(title, 0, 0); layout.Controls.Add(hint, 0, 1); layout.Controls.Add(button, 0, 2); page.Controls.Add(layout);
    }

    private Panel MakeCard(TableLayoutPanel root, int row, out Label title)
    {
        var card = new Panel { Dock = DockStyle.Fill, BackColor = Panel, Padding = new Padding(14, 8, 14, 8), Margin = new Padding(0, 0, 0, 8) };
        card.Paint += (_, e) => { using var pen = new Pen(Color.FromArgb(48, 34, 79)); e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1); };
        title = MakeLabel("", 9, Color.FromArgb(177, 166, 193), true); title.Location = new Point(14, 7); title.AutoSize = true; card.Controls.Add(title); root.Controls.Add(card, 0, row); return card;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmHotkey && m.WParam.ToInt32() == HotkeyId)
        {
            if (IsRunning || AdvancedTools.HasActiveOperation) StopRun();
            else if (tabs.SelectedTab == keyboardPage) _ = StartKeyboardAsync();
            else if (tabs.SelectedTab == mousePage) _ = StartMouseAsync();
        }
        base.WndProc(ref m);
    }

    private static Label MakeLabel(string text, float size, Color color, bool bold) => new() { Text = text, Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular), ForeColor = color, BackColor = Color.Transparent };
    private static void StyleInput(Control c) { c.BackColor = Color.FromArgb(35, 30, 46); c.ForeColor = Color.WhiteSmoke; c.Font = new Font("Segoe UI", 10F); if (c is ComboBox cb) cb.FlatStyle = FlatStyle.Flat; }
    private static void StyleButton(Button b, Color back, Color fore) { b.BackColor = back; b.ForeColor = fore; b.UseVisualStyleBackColor = false; b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderSize = 0; b.Font = new Font("Segoe UI", 9F, FontStyle.Bold); b.Dock = DockStyle.Fill; b.Cursor = Cursors.Hand; }

    private sealed record KeyChoice(string Name, Keys Key)
    {
        public override string ToString() => $"{Name}  ({Key})";
    }
}
