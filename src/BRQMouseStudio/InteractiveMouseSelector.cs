using System.Drawing.Drawing2D;

namespace BRQMouseStudio;

/// <summary>Visible, keyboard-accessible selector whose choices map directly to MouseAction indexes.</summary>
internal sealed class InteractiveMouseSelector : Control
{
    private int selectedIndex;
    private int hoverIndex = -1;
    private static readonly Color Accent = Color.FromArgb(166, 107, 255);
    private static readonly string[] Labels = ["Left Click", "Right Click", "Middle Click", "Scroll Up", "Scroll Down"];

    internal event Action<int>? SelectionChanged;
    internal int SelectedIndex => selectedIndex;

    internal InteractiveMouseSelector()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.Selectable, true);
        TabStop = true;
        MinimumSize = new Size(300, 78);
        Height = 84;
        BackColor = Color.FromArgb(24, 20, 32);
        AccessibleRole = AccessibleRole.Pane;
        AccessibleName = "Interactive mouse action selector";
        AccessibleDescription = "Choose left click, right click, middle click, scroll up, or scroll down. Use arrow keys and Enter.";
        Cursor = Cursors.Hand;
    }

    internal void SetSelectedIndex(int index)
    {
        if (index is < 0 or > 4) return;
        if (selectedIndex == index) { Invalidate(); return; }
        selectedIndex = index;
        Invalidate();
        SelectionChanged?.Invoke(index);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int next = HitTest(e.Location);
        if (hoverIndex == next) return;
        hoverIndex = next;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hoverIndex = -1; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        int hit = HitTest(e.Location);
        if (hit >= 0) SetSelectedIndex(hit);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Left or Keys.Up) { SetSelectedIndex((selectedIndex + 4) % 5); e.Handled = true; }
        else if (e.KeyCode is Keys.Right or Keys.Down) { SetSelectedIndex((selectedIndex + 1) % 5); e.Handled = true; }
        else if (e.KeyCode is Keys.Enter or Keys.Space) { SelectionChanged?.Invoke(selectedIndex); e.Handled = true; }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(BackColor);
        float unit = Math.Min(Width / 440f, Height / 124f);
        float mx = 18 * unit, my = 8 * unit, mw = 118 * unit, mh = 102 * unit;
        var body = new RectangleF(mx, my, mw, mh);
        using (var path = Rounded(body, 34 * unit))
        using (var fill = new SolidBrush(Color.FromArgb(31, 26, 42)))
        using (var outline = new Pen(Color.FromArgb(136, 109, 171), 1.3f * unit))
        {
            g.FillPath(fill, path);
            g.DrawPath(outline, path);
        }

        var left = new RectangleF(mx + 2 * unit, my + 2 * unit, mw / 2 - 3 * unit, 47 * unit);
        var right = new RectangleF(mx + mw / 2 + unit, my + 2 * unit, mw / 2 - 3 * unit, 47 * unit);
        DrawZone(g, left, 0, "L");
        DrawZone(g, right, 1, "R");
        using (var seam = new Pen(Color.FromArgb(92, 78, 111), unit)) g.DrawLine(seam, mx + mw / 2, my + 5 * unit, mx + mw / 2, my + 43 * unit);
        var wheel = new RectangleF(mx + mw / 2 - 7 * unit, my + 27 * unit, 14 * unit, 24 * unit);
        DrawZone(g, wheel, 2, "•");

        DrawZone(g, new RectangleF(mx + mw + 22 * unit, my + 7 * unit, 128 * unit, 36 * unit), 3, "↑   SCROLL UP");
        DrawZone(g, new RectangleF(mx + mw + 22 * unit, my + 52 * unit, 128 * unit, 36 * unit), 4, "↓   SCROLL DOWN");
        string current = Labels[selectedIndex];
        using var text = new SolidBrush(Color.FromArgb(224, 212, 241));
        using var font = new Font("Segoe UI", Math.Max(7.5f, 9f * unit), FontStyle.Bold);
        g.DrawString("SELECTED  ·  " + current, font, text, new PointF(mx + mw + 22 * unit, my + 94 * unit));
        if (Focused) ControlPaint.DrawFocusRectangle(g, ClientRectangle, ForeColor, BackColor);
    }

    private void DrawZone(Graphics g, RectangleF area, int index, string label)
    {
        bool active = selectedIndex == index;
        bool hover = hoverIndex == index;
        var fillColor = active ? Color.FromArgb(89, 53, 133) : hover ? Color.FromArgb(49, 39, 65) : Color.FromArgb(26, 22, 35);
        using var path = Rounded(area, Math.Max(3, area.Height * .25f));
        using var fill = new SolidBrush(fillColor);
        using var pen = new Pen(active ? Accent : hover ? Color.FromArgb(139, 111, 173) : Color.FromArgb(65, 56, 78), active ? 1.6f : 1f);
        using var fore = new SolidBrush(active ? Color.White : Color.FromArgb(183, 167, 204));
        using var font = new Font("Segoe UI", Math.Max(6.5f, area.Width < 30 ? 8f : area.Height < 26 ? 7f : 8f), FontStyle.Bold);
        g.FillPath(fill, path); g.DrawPath(pen, path);
        var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(label, font, fore, area, format);
    }

    private int HitTest(Point p)
    {
        float unit = Math.Min(Width / 440f, Height / 124f);
        float mx = 18 * unit, my = 8 * unit, mw = 118 * unit;
        if (new RectangleF(mx + mw + 22 * unit, my + 7 * unit, 128 * unit, 36 * unit).Contains(p)) return 3;
        if (new RectangleF(mx + mw + 22 * unit, my + 52 * unit, 128 * unit, 36 * unit).Contains(p)) return 4;
        if (new RectangleF(mx + mw / 2 - 9 * unit, my + 25 * unit, 18 * unit, 30 * unit).Contains(p)) return 2;
        if (p.X >= mx && p.X < mx + mw && p.Y >= my && p.Y < my + 48 * unit)
            return p.X < mx + mw / 2 ? 0 : 1;
        return -1;
    }

    private static GraphicsPath Rounded(RectangleF rect, float radius)
    {
        float d = Math.Min(radius * 2, Math.Min(rect.Width, rect.Height));
        var path = new GraphicsPath();
        path.AddArc(rect.X, rect.Y, d, d, 180, 90); path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90); path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure(); return path;
    }
}
