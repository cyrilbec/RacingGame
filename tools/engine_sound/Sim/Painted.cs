namespace EngineSound.Sim;

/// <summary>
/// Contrôle peint aux couleurs de la vue. <see cref="Compose"/> place, mesure et dessine de la même façon ; ses unités sont logiques.
/// </summary>
public abstract class Painted : Control
{
    protected const float Margin0 = 10;
    protected static readonly Font Strong = new("Segoe UI", 13, FontStyle.Bold, GraphicsUnit.Pixel), Plain = new("Segoe UI", 12, GraphicsUnit.Pixel);
    private static readonly StringFormat Wrapped = new(StringFormat.GenericTypographic);
    private static readonly Graphics Ruler = MakeRuler();
    private readonly List<(RectangleF Area, Action Press)> _hits = [];
    /// <summary>Faux pendant une mesure.</summary>
    private bool _drawing;

    protected Painted()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        BackColor = Theme.Back;
        Margin = Padding.Empty;
    }

    private static Graphics MakeRuler()
    {
        Graphics g = Graphics.FromImage(new Bitmap(1, 1));
        Theme.Prepare(g);
        return g;
    }

    protected float Scaling => DeviceDpi / 96f;
    protected float Wide => Width / Scaling;

    /// <summary>Dessine à partir du haut et rend la hauteur prise.</summary>
    protected abstract float Compose(Graphics g);

    /// <summary>Donne au contrôle la hauteur de son contenu.</summary>
    public void Fit()
    {
        _hits.Clear();
        int height = (int)Math.Ceiling(Compose(Ruler) * Scaling);
        if (Height != height) Height = height;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Theme.Prepare(e.Graphics);
        e.Graphics.ScaleTransform(Scaling, Scaling);
        _hits.Clear();
        _drawing = true;
        try { Compose(e.Graphics); }
        finally { _drawing = false; }
    }

    /// <summary>Texte sur plusieurs lignes ; rend sa hauteur.</summary>
    protected float Write(Graphics g, string text, Font font, Color color, float x, float y, float width)
    {
        if (text.Length == 0) return 0;
        float height = Ruler.MeasureString(text, font, new SizeF(width - 4, 1000), Wrapped).Height;
        if (_drawing) g.DrawString(text, font, Theme.Brush(color), new RectangleF(x, y, width, height + 2), Wrapped);
        return height;
    }

    protected void Fill(Graphics g, Color color, RectangleF area) { if (_drawing) g.FillRectangle(Theme.Brush(color), area); }

    /// <summary>Bouton ; rend sa largeur.</summary>
    protected float Chip(Graphics g, string text, float x, float y, bool on, Color color, Action press)
    {
        RectangleF area = new(x, y, Theme.Width(Ruler, text, Plain) + 16, 21);
        if (_drawing)
        {
            if (on) g.FillRectangle(Theme.Brush(Color.FromArgb(60, color)), area);
            g.DrawRectangle(Theme.Pen(on ? color : Theme.Line, 1), area.X, area.Y, area.Width, area.Height);
            Theme.Text(g, text, Plain, on ? Theme.Ink : Theme.Dim, x + 8, y + 2);
        }
        _hits.Add((area, press));
        return area.Width;
    }

    /// <summary>Boutons qui passent à la ligne ; rend la hauteur prise.</summary>
    protected float Chips(Graphics g, IEnumerable<(string Text, bool On, Color Color, Action Press)> chips, float x, float y)
    {
        float at = x, top = y;
        foreach (var (text, on, color, press) in chips)
        {
            float width = Theme.Width(Ruler, text, Plain) + 16;
            if (at > x && at + width > Wide - Margin0) (at, y) = (x, y + 26);
            at += Chip(g, text, at, y, on, color, press) + 5;
        }
        return y + 26 - top;
    }

    protected PointF Logical(Point p) => new(p.X / Scaling, p.Y / Scaling);

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        PointF p = Logical(e.Location);
        (_, Action? press) = _hits.Find(h => h.Area.Contains(p));
        press?.Invoke();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        PointF p = Logical(e.Location);
        Cursor = _hits.Exists(h => h.Area.Contains(p)) ? Cursors.Hand : Cursors.Default;
    }
}
