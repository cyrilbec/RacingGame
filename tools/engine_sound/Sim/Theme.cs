using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace EngineSound.Sim;

/// <summary>Couleurs, polices et petits tracés communs à la vue ; brosses et plumes gardées d'une image à l'autre.</summary>
public static class Theme
{
    public static readonly Color Back = Color.FromArgb(9, 13, 21), Grid = Color.FromArgb(24, 33, 48), Line = Color.FromArgb(44, 58, 78),
        Ink = Color.FromArgb(228, 236, 244), Dim = Color.FromArgb(125, 142, 165), Faint = Color.FromArgb(78, 93, 116),
        Live = Color.FromArgb(56, 214, 194), Warm = Color.FromArgb(255, 180, 62), Red = Color.FromArgb(255, 72, 100),
        Blue = Color.FromArgb(84, 152, 255), Violet = Color.FromArgb(158, 122, 255);

    private const string Family = "Segoe UI", Figures = "Consolas";

    // Tailles en unités logiques : la vue met le tracé à l'échelle de l'écran.
    public static readonly Font Tiny = new(Family, 10, GraphicsUnit.Pixel), Small = new(Family, 11, GraphicsUnit.Pixel),
        Head = new(Family, 11, FontStyle.Bold, GraphicsUnit.Pixel), Title = new(Family, 21, FontStyle.Bold, GraphicsUnit.Pixel),
        Mono = new(Figures, 11, GraphicsUnit.Pixel), MonoBold = new(Figures, 11, FontStyle.Bold, GraphicsUnit.Pixel);

    private static readonly Dictionary<int, SolidBrush> Brushes = [];
    private static readonly Dictionary<(int, float), Pen> Pens = [];
    private static readonly Dictionary<int, Font> Big = [];
    private static readonly StringFormat Tight = new(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap };

    /// <summary>Gros chiffres gras, de la taille demandée.</summary>
    public static Font Digits(float size)
    {
        int key = Math.Max(8, (int)size);
        if (!Big.TryGetValue(key, out Font? font)) Big[key] = font = new Font(Family, key, FontStyle.Bold, GraphicsUnit.Pixel);
        return font;
    }

    /// <summary>Les couleurs sont arrondies : une teinte qui varie en continu ne remplit pas le cache.</summary>
    private static Color Round(Color c) => Color.FromArgb(c.A & 0xFC, c.R & 0xFC, c.G & 0xFC, c.B & 0xFC);

    public static SolidBrush Brush(Color color)
    {
        Color c = Round(color);
        if (Brushes.TryGetValue(c.ToArgb(), out SolidBrush? brush)) return brush;
        if (Brushes.Count > 3000)
        {
            foreach (SolidBrush b in Brushes.Values) b.Dispose();
            Brushes.Clear();
        }
        return Brushes[c.ToArgb()] = new SolidBrush(c);
    }

    /// <summary>Plume aux extrémités et angles ronds ; jusqu'à 1, un trait d'un pixel, bien plus rapide.</summary>
    public static Pen Pen(Color color, float width)
    {
        Color c = Round(color);
        (int, float) key = (c.ToArgb(), MathF.Round(width * 4) / 4);
        if (Pens.TryGetValue(key, out Pen? pen)) return pen;
        if (Pens.Count > 3000)
        {
            foreach (Pen p in Pens.Values) p.Dispose();
            Pens.Clear();
        }
        return Pens[key] = key.Item2 <= 1 ? new Pen(c, 0) : new Pen(c, key.Item2) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
    }

    public static float Width(Graphics g, string text, Font font) => g.MeasureString(text, font, PointF.Empty, Tight).Width;

    /// <summary>Texte dont <paramref name="x"/> est le bord gauche (align 0), le milieu (.5) ou le bord droit (1) ; rend sa largeur.</summary>
    public static float Text(Graphics g, string text, Font font, Color color, float x, float y, float align = 0)
    {
        float width = align == 0 ? 0 : Width(g, text, font);
        g.DrawString(text, font, Brush(color), x - width * align, y, Tight);
        return width;
    }

    public static void Prepare(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
    }
}
