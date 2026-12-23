using System.Drawing.Drawing2D;

namespace VeloCopy;

internal static class Theme
{
    public static readonly Color Bg = Color.FromArgb(16, 16, 18);            // grafite quase preto
    public static readonly Color Surface = Color.FromArgb(23, 24, 27);       // grafite
    public static readonly Color Surface2 = Color.FromArgb(35, 37, 42);      // grafite claro
    public static readonly Color Border = Color.FromArgb(54, 57, 65);
    public static readonly Color Text = Color.FromArgb(232, 233, 236);
    public static readonly Color Muted = Color.FromArgb(152, 156, 165);
    public static readonly Color Accent = Color.FromArgb(229, 72, 77);       // vermelho
    public static readonly Color AccentHover = Color.FromArgb(242, 90, 95);
    public static readonly Color AccentSoft = Color.FromArgb(255, 138, 92);  // coral (gradiente)
    public static readonly Color Green = Color.FromArgb(61, 214, 140);
    public static readonly Color Red = Color.FromArgb(255, 99, 105);

    public static readonly Font Ui = new("Segoe UI", 9f);
    public static readonly Font UiBold = new("Segoe UI", 9f, FontStyle.Bold);
    public static readonly Font Small = new("Segoe UI", 8f);
    public static readonly Font Title = new("Segoe UI Semibold", 11f);

    public static Button Button(string text, bool primary)
    {
        var b = new Button
        {
            Text = text,
            FlatStyle = FlatStyle.Flat,
            Font = UiBold,
            Height = 32,
            Cursor = Cursors.Hand,
            BackColor = primary ? Accent : Surface2,
            ForeColor = primary ? Color.White : Text,
        };
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = primary ? AccentHover : Border;
        b.FlatAppearance.MouseDownBackColor = primary ? Accent : Surface;
        return b;
    }

    public static CheckBox Check(string text) => new()
    {
        Text = text,
        AutoSize = true,
        ForeColor = Muted,
        BackColor = Color.Transparent,
        Font = Ui,
        Cursor = Cursors.Hand,
    };

    public static Label Label(string text, Color? color = null, Font? font = null) => new()
    {
        Text = text,
        AutoSize = true,
        ForeColor = color ?? Text,
        BackColor = Color.Transparent,
        Font = font ?? Ui,
    };

    public static TextBox TextBox(bool readOnly)
    {
        var t = new TextBox
        {
            ReadOnly = readOnly,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = Surface2,
            ForeColor = Text,
            Font = Ui,
            Height = 28,
        };
        return t;
    }
}

internal sealed class FlatProgressBar : Control
{
    private double _value;
    private int _shimmer;

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public double Value
    {
        get => _value;
        set
        {
            var v = Math.Clamp(value, 0, 1);
            if (Math.Abs(v - _value) < 0.0005) return;
            _value = v;
            Invalidate();
        }
    }

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool Indeterminate { get; set; }

    public FlatProgressBar()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Height = 14;
    }

    public void Shimmer()
    {
        _shimmer = (_shimmer + 14) % Math.Max(1, Width);
        if (Indeterminate) Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var full = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
        using (var bg = new SolidBrush(Theme.Surface2))
        using (var p = Rounded(full, Height / 2))
            g.FillPath(bg, p);

        if (Indeterminate)
        {
            int seg = Math.Max(40, Width / 4);
            int x = _shimmer % (Width + seg) - seg;
            var r = new Rectangle(x, 0, seg, full.Height);
            using var fg = new SolidBrush(Theme.Accent);
            using var clip = Rounded(full, Height / 2);
            var old = g.Clip;
            g.SetClip(clip);
            g.FillRectangle(fg, r);
            g.Clip = old;
            return;
        }

        int w = (int)(full.Width * _value);
        if (w <= 0) return;
        var fill = new Rectangle(0, 0, w, full.Height);
        using (var fg = new LinearGradientBrush(new Rectangle(0, 0, Math.Max(w, 1) + Height, full.Height),
                   Theme.Accent, Theme.AccentSoft, LinearGradientMode.Horizontal))
        using (var p = Rounded(full, Height / 2))
        {
            var old = g.Clip;
            g.SetClip(p);
            g.FillRectangle(fg, fill);
            g.Clip = old;
        }
    }

    private static GraphicsPath Rounded(Rectangle r, int radius)
    {
        var p = new GraphicsPath();
        int d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 1) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}
