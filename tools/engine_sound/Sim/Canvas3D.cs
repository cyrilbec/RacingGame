using System.Drawing.Drawing2D;

namespace EngineSound.Sim;

/// <summary>Point ou vecteur de la scène : x le long du vilebrequin, y vers le haut, z vers l'observateur.</summary>
public readonly record struct V3(double X, double Y, double Z)
{
    public static V3 operator +(V3 a, V3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static V3 operator -(V3 a, V3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static V3 operator *(V3 a, double k) => new(a.X * k, a.Y * k, a.Z * k);
    public double Dot(V3 b) => X * b.X + Y * b.Y + Z * b.Z;
    public V3 Cross(V3 b) => new(Y * b.Z - Z * b.Y, Z * b.X - X * b.Z, X * b.Y - Y * b.X);
    public V3 Unit() => this * (1 / Math.Max(1e-9, Math.Sqrt(Dot(this))));
}

/// <summary>
/// Dessin en volume sans bibliothèque 3D : chaque pièce est projetée, ombrée à plat, cernée d'un trait, puis peinte de la plus
/// lointaine à la plus proche. Suffit pour un moteur, et marche aussi en Bureau à distance.
/// </summary>
public sealed class Canvas3D
{
    private static readonly V3 Light = new V3(-.35, .85, .55).Unit();
    private const int Levels = 24;
    private static readonly Bitmap[] Halos = Enumerable.Range(1, Levels).Select(i => MakeHalo(i / (double)Levels)).ToArray();
    private readonly List<(double Near, int Order, Action<Graphics> Paint)> _items = [];
    private double _cy, _sy, _cp, _sp, _scale;
    private PointF _middle;

    public double Yaw = -.42, Pitch = .36, Zoom = 1;
    public V3 Target;
    /// <summary>Non nul : les pièces pleines y notent leurs points projetés, pour cadrer le moteur.</summary>
    public List<PointF>? Bounds;

    public void Begin(PointF middle, double scale)
    {
        _items.Clear();
        (_middle, _scale) = (middle, scale * Zoom);
        (_sy, _cy) = Math.SinCos(Yaw);
        (_sp, _cp) = Math.SinCos(Pitch);
    }

    public void Paint(Graphics g)
    {
        _items.Sort((a, b) => a.Near != b.Near ? a.Near.CompareTo(b.Near) : a.Order.CompareTo(b.Order));
        foreach (var item in _items) item.Paint(g);
    }

    private void Add(double near, Action<Graphics> paint) => _items.Add((near, _items.Count, paint));

    private double Near(V3 p) => (p - Target).Dot(new V3(-_sy * _cp, _sp, _cy * _cp));
    public bool Faces(V3 normal) => normal.Dot(new V3(-_sy * _cp, _sp, _cy * _cp)) > 0;
    private double Size(V3 p) => _scale / (1 - Near(p) * .028);

    public PointF Project(V3 p)
    {
        V3 q = p - Target;
        double x = _cy * q.X + _sy * q.Z, z = -_sy * q.X + _cy * q.Z, k = Size(p);
        return new PointF((float)(_middle.X + x * k), (float)(_middle.Y - (_cp * q.Y - _sp * z) * k));
    }

    public static Color Shade(Color c, double k) => Color.FromArgb(c.A, Scale(c.R, k), Scale(c.G, k), Scale(c.B, k));
    public static Color Mix(Color a, Color b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
    }
    private static int Scale(int v, double k) => (int)Math.Clamp(v * k, 0, 255);

    private static Bitmap MakeHalo(double strength)
    {
        const int n = 48;
        Bitmap b = new(n, n, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                double dx = x - (n - 1) / 2.0, dy = y - (n - 1) / 2.0, r = Math.Sqrt(dx * dx + dy * dy) / (n / 2), a = r < 1 ? (1 - r) * (1 - r) : 0;
                b.SetPixel(x, y, Color.FromArgb((int)(255 * a * strength), 255, (int)(138 + 100 * a), (int)(46 + 130 * a * a)));
            }
        return b;
    }

    private static void Glow(Graphics g, PointF at, double radius, double alpha)
    {
        if (alpha <= .03) return;
        float r = (float)Math.Max(1, radius);
        g.DrawImage(Halos[Math.Clamp((int)(alpha * Levels), 0, Levels - 1)], at.X - r, at.Y - r, 2 * r, 2 * r);
    }

    /// <summary>Lueur ronde ; <paramref name="lift"/> la rapproche pour qu'elle passe devant les pièces voisines.</summary>
    public void Glow(V3 at, double radius, double alpha, double lift = 0) => Add(Near(at) + lift, g => Glow(g, Project(at), radius * Size(at), alpha));

    public void Label(V3 at, string text, Font font, Color color, double lift = .5) => Add(Near(at) + lift, g =>
    {
        PointF p = Project(at);
        Theme.Text(g, text, font, color, p.X, p.Y - font.Size * .6f, .5f);
    });

    /// <summary>Pavé : centre et trois demi-axes. Translucide, ses faces arrière se voient au travers.</summary>
    public void Box(V3 centre, V3 a, V3 b, V3 c, Color color, Color edge, double lift = 0)
    {
        foreach (var (n, u, v) in new[] { (a, b, c), (a * -1, b, c), (b, a, c), (b * -1, a, c), (c, a, b), (c * -1, a, b) })
        {
            bool front = Faces(n);
            if (!front && color.A == 255) continue;
            V3 m = centre + n;
            PointF[] face = [Project(m + u + v), Project(m + u - v), Project(m - u - v), Project(m - u + v)];
            Bounds?.AddRange(face);
            Color fill = Shade(color, .62 + .5 * Math.Max(0, n.Unit().Dot(Light))), line = front ? edge : Color.FromArgb(edge.A / 3, edge);
            Add(color.A == 255 ? Near(centre) + lift + .01 * Near(m) : Near(m) + lift, g =>
            {
                // D'une face arrière, seul le contour se voit.
                if (front) Fill(g, Theme.Brush(fill), face);
                g.DrawPolygon(Theme.Pen(line, 1), face);
            });
        }
    }

    private PointF[] Circle(V3 centre, V3 axis, double radius, int n = 18)
    {
        V3 u = axis.Cross(Math.Abs(axis.Y) < .9 ? new V3(0, 1, 0) : new V3(1, 0, 0)).Unit(), v = axis.Cross(u);
        PointF[] p = new PointF[n];
        for (int i = 0; i < n; i++)
        {
            var (s, c) = Math.SinCos(2 * Math.PI * i / n);
            p[i] = Project(centre + u * (radius * c) + v * (radius * s));
        }
        return p;
    }

    /// <summary>Cylindre ou tronc de cône, cerné d'un trait ; <paramref name="cap"/> colore la face visible.</summary>
    public void Cylinder(V3 a, V3 b, double ra, double rb, Color color, Color edge, Color? cap = null, double lift = 0)
    {
        V3 axis = (b - a).Unit();
        double width = Math.Max(ra, rb) * Size(a);
        int n = width > 24 ? 26 : width > 8 ? 16 : 10;
        PointF[] pa = Circle(a, axis, ra, n), pb = Circle(b, axis, rb, n), hull = Hull([.. pa, .. pb]), near = Faces(axis) ? pb : pa;
        Bounds?.AddRange(hull);
        PointF qa = Project(a), qb = Project(b);
        double dx = qb.X - qa.X, dy = qb.Y - qa.Y, length = Math.Sqrt(dx * dx + dy * dy);
        // Dégradé en travers de l'axe projeté : un reflet au tiers, les bords sombres.
        PointF across = length < 1 ? new PointF(.7f, -.7f) : new PointF((float)(-dy / length), (float)(dx / length));
        if (across.Y > 0 || (across.Y == 0 && across.X > 0)) across = new PointF(-across.X, -across.Y);
        Color face = cap ?? Shade(color, .75 + .45 * Math.Abs(axis.Dot(Light)));
        Add(Near((a + b) * .5) + lift, g =>
        {
            Body(g, hull, qa, across, (float)(width * 1.08), color);
            g.DrawPolygon(Theme.Pen(edge, 1), hull);
            if (width < 4) return;
            Fill(g, Theme.Brush(face), near);
            g.DrawPolygon(Theme.Pen(edge, 1), near);
        });
    }

    private static void Body(Graphics g, PointF[] hull, PointF centre, PointF across, float half, Color color)
    {
        if (half < 10)
        {
            Fill(g, Theme.Brush(color), hull);
            return;
        }
        using LinearGradientBrush brush = new(new PointF(centre.X + across.X * half, centre.Y + across.Y * half),
            new PointF(centre.X - across.X * half, centre.Y - across.Y * half), color, color);
        brush.InterpolationColors = new ColorBlend { Colors = [Shade(color, .8), Shade(color, 1.35), color, Shade(color, .5)], Positions = [0, .3f, .55f, 1] };
        Fill(g, brush, hull);
    }

    /// <summary>Remplissage sans lissage, bien plus rapide : le trait dessiné ensuite adoucit le bord.</summary>
    private static void Fill(Graphics g, Brush brush, PointF[] points)
    {
        g.SmoothingMode = SmoothingMode.None;
        g.FillPolygon(brush, points, FillMode.Winding);
        g.SmoothingMode = SmoothingMode.AntiAlias;
    }

    public void Line(V3 a, V3 b, Color color, float width, double lift = 0)
    {
        PointF pa = Project(a), pb = Project(b);
        Add(Near((a + b) * .5) + lift, g => g.DrawLine(Theme.Pen(color, width), pa, pb));
    }

    public void Ring(V3 centre, V3 axis, double radius, Color color, float width, double lift = 0)
    {
        PointF[] p = Circle(centre, axis.Unit(), radius, 22);
        Add(Near(centre) + lift, g => g.DrawPolygon(Theme.Pen(color, width), p));
    }

    /// <summary>Tube courbe, avec les bouffées qui le parcourent (position de 0 à 1, force de 0 à 1).</summary>
    public void Tube(V3[] path, double radius, Color color, Color edge, IReadOnlyList<(double At, double Strength)>? puffs = null, double lift = 0)
    {
        PointF[] p = path.Select(Project).ToArray();
        Bounds?.AddRange(p);
        V3 middle = path.Aggregate((a, b) => a + b) * (1.0 / path.Length);
        float w = (float)Math.Max(1.2, 2 * radius * Size(middle));
        Add(Near(middle) + lift, g =>
        {
            Pipe(g, p, w, color, edge);
            foreach (var (at, strength) in puffs ?? []) Puff(g, p, at, strength, w);
        });
    }

    /// <summary>Ruban rempli entre deux bords : bien plus rapide qu'une plume large.</summary>
    private static void Pipe(Graphics g, PointF[] p, float w, Color color, Color edge)
    {
        if (w < 4)
        {
            g.DrawLines(Theme.Pen(edge, w + 1.4f), p);
            g.DrawLines(Theme.Pen(color, w), p);
            return;
        }
        int n = p.Length;
        PointF[] left = new PointF[n], right = new PointF[n], ribbon = new PointF[2 * n], shine = new PointF[2 * n];
        for (int i = 0; i < n; i++)
        {
            PointF a = p[Math.Max(0, i - 1)], b = p[Math.Min(n - 1, i + 1)];
            float dx = b.X - a.X, dy = b.Y - a.Y, length = MathF.Max(.01f, MathF.Sqrt(dx * dx + dy * dy)), nx = -dy / length * w / 2, ny = dx / length * w / 2;
            if (ny > 0) (nx, ny) = (-nx, -ny);
            ribbon[i] = left[i] = new PointF(p[i].X + nx, p[i].Y + ny);
            ribbon[2 * n - 1 - i] = right[i] = new PointF(p[i].X - nx, p[i].Y - ny);
            shine[i] = new PointF(p[i].X + nx * .62f, p[i].Y + ny * .62f);
            shine[2 * n - 1 - i] = new PointF(p[i].X + nx * .2f, p[i].Y + ny * .2f);
        }
        Fill(g, Theme.Brush(color), ribbon);
        Fill(g, Theme.Brush(Shade(color, 1.4)), shine);
        g.DrawLines(Theme.Pen(edge, 1), left);
        g.DrawLines(Theme.Pen(edge, 1), right);
        // Bouche du tube à chaque extrémité.
        foreach (PointF end in new[] { p[0], p[n - 1] })
        {
            g.FillEllipse(Theme.Brush(color), end.X - w / 2, end.Y - w / 2, w, w);
            g.DrawEllipse(Theme.Pen(edge, .9f), end.X - w / 2, end.Y - w / 2, w, w);
        }
    }

    private static void Puff(Graphics g, PointF[] p, double at, double strength, float width)
    {
        double x = Math.Clamp(at, 0, 1) * (p.Length - 1);
        int i = Math.Min(p.Length - 2, (int)x);
        float f = (float)(x - i);
        PointF q = new(p[i].X + (p[i + 1].X - p[i].X) * f, p[i].Y + (p[i + 1].Y - p[i].Y) * f);
        Glow(g, q, width * (.75 + .9 * strength), .3 + .7 * strength);
    }

    /// <summary>Courbe de Bézier échantillonnée.</summary>
    public static V3[] Curve(V3 a, V3 b, V3 c, V3 d, int n = 14)
    {
        V3[] p = new V3[n];
        for (int i = 0; i < n; i++)
        {
            double t = i / (n - 1.0), s = 1 - t;
            p[i] = a * (s * s * s) + b * (3 * s * s * t) + c * (3 * s * t * t) + d * (t * t * t);
        }
        return p;
    }

    private static PointF[] Hull(PointF[] p)
    {
        Array.Sort(p, (a, b) => a.X != b.X ? a.X.CompareTo(b.X) : a.Y.CompareTo(b.Y));
        PointF[] h = new PointF[p.Length * 2];
        int k = 0;
        static float Turn(PointF o, PointF a, PointF b) => (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);
        for (int i = 0; i < p.Length; i++)
        {
            while (k >= 2 && Turn(h[k - 2], h[k - 1], p[i]) <= 0) k--;
            h[k++] = p[i];
        }
        for (int i = p.Length - 2, t = k + 1; i >= 0; i--)
        {
            while (k >= t && Turn(h[k - 2], h[k - 1], p[i]) <= 0) k--;
            h[k++] = p[i];
        }
        return h[..Math.Max(3, k - 1)];
    }
}
