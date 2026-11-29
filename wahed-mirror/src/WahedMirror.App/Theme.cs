using System.Drawing.Drawing2D;

namespace WahedMirror.App;

/// <summary>Physics Head palette + small custom-drawn controls (minimal, rounded).</summary>
static class Theme
{
    public static readonly Color Navy = ColorTranslator.FromHtml("#123b6e");
    public static readonly Color NavyDark = ColorTranslator.FromHtml("#0b2a52");
    public static readonly Color NavyDeep = ColorTranslator.FromHtml("#0d3263");
    public static readonly Color Blue = ColorTranslator.FromHtml("#1d62a6");
    public static readonly Color Yellow = ColorTranslator.FromHtml("#f7b81f");
    public static readonly Color Orange = ColorTranslator.FromHtml("#f26b1d");
    public static readonly Color Paper = ColorTranslator.FromHtml("#f5f5f2");
    public static readonly Color Line = ColorTranslator.FromHtml("#e2e5ea");
    public static readonly Color Muted = ColorTranslator.FromHtml("#6b7a90");
    public static readonly Color Green = ColorTranslator.FromHtml("#22a06b");
    public static readonly Color Red = ColorTranslator.FromHtml("#d64545");

    static readonly string Family = FontFamily.Families.Any(f => f.Name == "Leelawadee UI") ? "Leelawadee UI" : "Tahoma";
    public static Font Body(float size = 10f, FontStyle style = FontStyle.Regular) => new(Family, size, style);
    public static Font Mono(float size = 9f) =>
        new(FontFamily.Families.Any(f => f.Name == "Cascadia Mono") ? "Cascadia Mono" : "Consolas", size);

    public static GraphicsPath Rounded(RectangleF r, float radius)
    {
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        var p = new GraphicsPath();
        if (d <= 0) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static Color Mix(Color a, Color b, float t) => Color.FromArgb(
        (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
}

/// <summary>Navy→orange gradient header with the app name.</summary>
sealed class HeaderBar : Control
{
    public string Subtitle { get; set; } = "";

    public HeaderBar()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Dock = DockStyle.Top;
        Height = 76;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        var r = ClientRectangle;
        using (var bg = new LinearGradientBrush(r, Theme.NavyDeep, Theme.Orange, LinearGradientMode.Horizontal))
        {
            bg.InterpolationColors = new ColorBlend
            {
                Colors = [Theme.NavyDeep, ColorTranslator.FromHtml("#14457f"), ColorTranslator.FromHtml("#2b4a78"), Theme.Orange],
                Positions = [0f, 0.55f, 0.8f, 1f],
            };
            g.FillRectangle(bg, r);
        }
        // halftone dots, top-right
        using (var dot = new SolidBrush(Color.FromArgb(40, Color.White)))
            for (int x = r.Width - 120; x < r.Width; x += 12)
                for (int y = 6; y < r.Height; y += 12)
                    g.FillEllipse(dot, x, y, 3.5f, 3.5f);

        int left = (int)(20 * DeviceDpi / 96f);
        using var title = Theme.Body(16f, FontStyle.Bold);
        using var sub = Theme.Body(9.5f);
        var ts = g.MeasureString(Text, title);
        float y0 = (r.Height - ts.Height - g.MeasureString("ก", sub).Height + 4) / 2;
        // yellow accent bar
        using (var y = new SolidBrush(Theme.Yellow))
            g.FillPath(y, Theme.Rounded(new RectangleF(left, y0 + 6, 5, ts.Height - 10), 2.5f));
        TextRenderer.DrawText(g, Text, title, new Point(left + 12, (int)y0), Color.White);
        TextRenderer.DrawText(g, Subtitle, sub, new Point(left + 14, (int)(y0 + ts.Height - 4)), Color.FromArgb(210, 225, 240));
    }
}

/// <summary>Rounded card panel.</summary>
sealed class Card : Panel
{
    public Color Fill { get; set; } = Color.White;
    public Color Border { get; set; } = Theme.Line;
    public int Radius { get; set; } = 14;

    public Card()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Paper;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = Theme.Rounded(r, Radius * DeviceDpi / 96f);
        using var fill = new SolidBrush(Fill);
        using var pen = new Pen(Border);
        e.Graphics.FillPath(fill, path);
        e.Graphics.DrawPath(pen, path);
    }
}

/// <summary>Flat rounded button with hover/pressed/disabled states.</summary>
sealed class PillButton : Button
{
    public Color Fill { get; set; } = Theme.Navy;
    public Color TextColor { get; set; } = Color.White;
    public Color? Outline { get; set; }
    bool _hover, _down;

    public PillButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        Font = Theme.Body(10.5f, FontStyle.Bold);
        BackColor = Theme.Paper;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? BackColor);
        var r = new RectangleF(1, 1, Width - 3, Height - 3);
        using var path = Theme.Rounded(r, r.Height / 2);

        Color fill = Fill, text = TextColor;
        if (!Enabled) { fill = Outline is null ? ColorTranslator.FromHtml("#dde2e9") : Color.White; text = ColorTranslator.FromHtml("#9aa5b5"); }
        else if (_down) fill = Theme.Mix(Fill, Color.Black, 0.12f);
        else if (_hover) fill = Theme.Mix(Fill, Color.White, Outline is null ? 0.12f : 0f);

        using (var b = new SolidBrush(fill)) g.FillPath(b, path);
        if (Outline is Color o)
        {
            using var pen = new Pen(Enabled ? (_hover ? Theme.Navy : o) : Theme.Line, 1.5f);
            g.DrawPath(pen, path);
        }
        TextRenderer.DrawText(g, Text, Font, Rectangle.Round(r), text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }
}

/// <summary>Status chip: coloured dot + text.</summary>
sealed class StatusChip : Control
{
    public Color Dot { get; set; } = Theme.Muted;

    public StatusChip()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        Font = Theme.Body(10f, FontStyle.Bold);
        Height = 34;
    }

    public void Set(string text, Color dot) { Text = text; Dot = dot; Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.Paper);
        var size = TextRenderer.MeasureText(g, Text, Font);
        float h = Height - 4, pad = h * 0.45f, dot = h * 0.32f;
        float w = Math.Min(Width - 2, pad + dot + 8 + size.Width + pad);
        var r = new RectangleF(1, 2, w, h - 1);
        using (var bg = new SolidBrush(Theme.Mix(Dot, Color.White, 0.86f))) g.FillPath(bg, Theme.Rounded(r, r.Height / 2));
        using (var d = new SolidBrush(Dot)) g.FillEllipse(d, r.X + pad, r.Y + (r.Height - dot) / 2, dot, dot);
        TextRenderer.DrawText(g, Text, Font, new Rectangle((int)(r.X + pad + dot + 8), (int)r.Y, (int)(w - pad - dot - 8), (int)r.Height),
            Theme.Mix(Dot, Color.Black, 0.35f), TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
    }
}
