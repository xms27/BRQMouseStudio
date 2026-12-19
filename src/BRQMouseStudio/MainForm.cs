using System.Diagnostics;
using System.Runtime.InteropServices;

namespace BRQMouseStudio;

internal sealed class MainForm : Form
{
    private const int HotkeyId = 0xB701;
    private const int WmHotkey = 0x0312;
    private const uint ModNoRepeat = 0x4000;
    private static readonly Color Background = Color.FromArgb(12, 10, 17);
    private static readonly Color Panel = Color.FromArgb(24, 20, 32);
    private static readonly Color Purple = Color.FromArgb(166, 107, 255);

    private readonly TabControl tabs = new();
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
        MinimumSize = new Size(620, 650);
        Size = new Size(820, 760);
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
        tabs.Appearance = TabAppearance.Normal;
        tabs.SizeMode = TabSizeMode.Fixed;
        tabs.ItemSize = new Size(180, 34);
        tabs.Padding = new Point(18, 5);
        tabs.BackColor = Background;
        mousePage.BackColor = Background;
        keyboardPage.BackColor = Background;
        tabs.TabPages.AddRange([mousePage, keyboardPage, screenPage, macroPage]);
        Controls.Add(tabs);

        BuildMousePage();
        BuildKeyboardPage();
        BuildAdvancedEntryPage(screenPage, "إجراءات الشاشة", "Open Screen Actions", "افتح معاينة الشاشة وأضف نقاطًا بالنقر عليها.", () => AdvancedTools.ShowScreen(this));
        BuildAdvancedEntryPage(macroPage, "مسجل الماكرو", "Open Macro Recorder", "ابدأ التسجيل يدويًا فقط، ثم أوقفه لتحرير الخطوات وحفظها محليًا.", () => AdvancedTools.ShowMacro(this));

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
        var subtitle = MakeLabel("MOUSE STUDIO  /  0.5.0", 9, Color.Silver, true); subtitle.Location = new Point(68, 19); subtitle.AutoSize = true;
        languageButton.Text = "EN"; StyleButton(languageButton, Panel, Color.White); languageButton.Size = new Size(58, 34); languageButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        miniModeButton.Text = "Mini"; StyleButton(miniModeButton, Panel, Color.White); miniModeButton.Size = new Size(68, 34); miniModeButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        header.SizeChanged += (_, _) => { languageButton.Location = new Point(header.ClientSize.Width - 70, 6); miniModeButton.Location = new Point(header.ClientSize.Width - 148, 6); };
        miniModeButton.Click += (_, _) => ShowMiniMode();
        languageButton.Click += (_, _) => { isArabic = !isArabic; ApplyLanguage(); };
        header.Controls.AddRange([brand, subtitle, languageButton, miniModeButton]); root.Controls.Add(header, 0, 0);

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
    private static void StyleButton(Button b, Color back, Color fore) { b.BackColor = back; b.ForeColor = fore; b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderSize = 0; b.Font = new Font("Segoe UI", 9F, FontStyle.Bold); b.Dock = DockStyle.Fill; b.Cursor = Cursors.Hand; }

    private sealed record KeyChoice(string Name, Keys Key)
    {
        public override string ToString() => $"{Name}  ({Key})";
    }
}
