namespace EngineSound.Sim;

/// <summary>Autour des instruments : titre du véhicule, voyants et aide des touches, qui passent à la ligne au besoin.</summary>
public static class Chrome
{
    private const float Chip = 18, Gap = 5;

    /// <summary>Touches gardées à l'écran quand la place manque ; les autres sont sous F1.</summary>
    private static readonly (string Key, string Name)[] Short =
    [
        ("Entrée", "relancer"), ("Z ↑", "gaz"), ("S ↓", "frein"), ("A ←  E →", "rapports"), ("Espace", "embrayage"), ("Tab", "réglages"), ("F1", "toutes les touches")
    ];

    private static readonly (string Key, string Name)[] Help =
    [
        ("Entrée", "relancer le moteur calé"), ("Z ↑", "gaz"), ("S ↓", "frein"), ("A ←", "rétrograder"), ("E →", "monter"), ("Espace", "embrayage"),
        ("C", "habitacle, extérieur, bord de piste"), ("K", "casque ou haut-parleurs"), ("B", "détonation"), ("R", "enregistrer"), ("G", "boîte auto"), ("J", "compléments au moteur"),
        ("N", "moteur seul, ou avec la voiture"), ("Tab", "réglages"), ("F1", "liste des touches"), ("Échap", "arrêter le repérage"),
        ("V", "vibreur (maintenu)"), ("X", "dérive (maintenue)"), ("F", "roues bloquées (maintenu)"), ("U", "raclement (maintenu)"),
        ("1 à 9, 0", "essais : mur, mur en biais, glissière, voiture, saut, roues bloquées, dérive, patinage, vibreur, gravier"),
        ("H", "contacts calculés, ou anciens sons"),
        ("glisser", "tourner le moteur"), ("molette", "zoom"), ("double-clic", "recentrer"), ("jauge gaz", "doser à la souris"),
        ("manette", "gâchettes gaz et frein, RB/LB rapports, X embrayage, A relancer, B détonation")
    ];

    public static float TitleWidth(Graphics g, ViewData d) =>
        Math.Max(Theme.Width(g, d.Name, Theme.Title), Theme.Width(g, d.Architecture(), Theme.Small));

    public static void Title(Graphics g, ViewData d, float x, float y)
    {
        Theme.Text(g, d.Name, Theme.Title, Theme.Ink, x, y);
        Theme.Text(g, d.Architecture(), Theme.Small, Theme.Dim, x + 1, y + 27);
    }

    /// <summary>Place des éléments de largeurs données sur des lignes ; rend les rectangles et la hauteur prise.</summary>
    private static (RectangleF[] Places, float Height) Flow(IReadOnlyList<float> widths, RectangleF area)
    {
        RectangleF[] places = new RectangleF[widths.Count];
        float x = area.X, y = area.Y;
        for (int i = 0; i < widths.Count; i++)
        {
            if (x > area.X && x + widths[i] > area.Right) (x, y) = (area.X, y + Chip + Gap);
            places[i] = new RectangleF(x, y, Math.Min(widths[i], area.Width), Chip);
            x += widths[i] + Gap;
        }
        return (places, y + Chip - area.Y);
    }

    private static float[] LampWidths(Graphics g, ViewData d, bool compact) =>
        d.Lamps.Select(l => Theme.Width(g, l.Name, Theme.Small) + (l.Key.Length > 0 ? Theme.Width(g, l.Key, Theme.Tiny) + 5 : 0) + (compact ? 12 : 24)).ToArray();

    /// <summary>Hauteur des voyants et de la ligne d'état sous eux.</summary>
    public static float LampsHeight(Graphics g, ViewData d, float width, bool compact) =>
        Flow(LampWidths(g, d, compact), new RectangleF(0, 0, width, 0)).Height + 16;

    public static void Lamps(Graphics g, ViewData d, RectangleF area, bool compact)
    {
        var (places, height) = Flow(LampWidths(g, d, compact), area);
        for (int i = 0; i < d.Lamps.Length; i++)
        {
            var (key, name, on) = d.Lamps[i];
            RectangleF p = places[i];
            Color color = name is "coupure" or "patinage retenu" ? Theme.Warm : name == "enregistrement" ? Theme.Red : Theme.Live;
            if (on) g.FillRectangle(Theme.Brush(Color.FromArgb(36, color)), p);
            g.DrawRectangle(Theme.Pen(on ? Color.FromArgb(150, color) : Theme.Line, 1), p.X, p.Y, p.Width, p.Height);
            if (!compact) g.FillEllipse(Theme.Brush(on ? color : Theme.Line), p.X + 6, p.Y + 6, 6, 6);
            Theme.Text(g, name, Theme.Small, on ? Theme.Ink : Theme.Dim, p.X + (compact ? 5 : 17), p.Y + 2);
            if (key.Length > 0) Theme.Text(g, key, Theme.Tiny, Theme.Faint, p.Right - 4, p.Y + 3, 1);
        }
        Theme.Text(g, d.Status, Theme.Small, Theme.Dim, area.X, area.Y + height + 2);
    }

    private static float[] HelpWidths(Graphics g, (string Key, string Name)[] list) =>
        list.Select(h => Theme.Width(g, h.Key, Theme.Tiny) + Theme.Width(g, h.Name, Theme.Small) + 20).ToArray();

    public static float HelpHeight(Graphics g, float width, bool compact) =>
        Flow(HelpWidths(g, compact ? Short : Help), new RectangleF(0, 0, width, 0)).Height;

    public static void Keys(Graphics g, RectangleF area, bool compact)
    {
        var list = compact ? Short : Help;
        var (places, _) = Flow(HelpWidths(g, list), area);
        for (int i = 0; i < list.Length; i++)
        {
            RectangleF p = places[i];
            float key = Theme.Width(g, list[i].Key, Theme.Tiny) + 8;
            g.DrawRectangle(Theme.Pen(Theme.Line, 1), p.X, p.Y + 1, key, Chip - 3);
            Theme.Text(g, list[i].Key, Theme.Tiny, Theme.Ink, p.X + 4, p.Y + 3);
            Theme.Text(g, list[i].Name, Theme.Small, Theme.Dim, p.X + key + 5, p.Y + 2);
        }
    }

    /// <summary>Toutes les touches, par-dessus la vue (F1).</summary>
    public static void Overlay(Graphics g, SizeF size)
    {
        float width = Math.Min(size.Width - 40, 660), inner = width - 32;
        float height = HelpHeight(g, inner, false) + 52;
        RectangleF box = new((size.Width - width) / 2, Math.Max(10, (size.Height - height) / 2), width, height);
        g.FillRectangle(Theme.Brush(Color.FromArgb(244, Theme.Back)), box);
        g.DrawRectangle(Theme.Pen(Theme.Live, 1), box.X, box.Y, box.Width, box.Height);
        Theme.Text(g, "Touches  (F1 pour fermer)", Theme.Head, Theme.Ink, box.X + 16, box.Y + 14);
        Keys(g, new RectangleF(box.X + 16, box.Y + 38, inner, height), false);
    }
}
