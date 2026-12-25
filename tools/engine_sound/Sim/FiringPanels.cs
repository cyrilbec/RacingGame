using System.Drawing.Drawing2D;

namespace EngineSound.Sim;

/// <summary>Allumages des dernières 500 ms, calculés au vrai régime et non à celui de l'image.</summary>
public sealed class FiringLog
{
    public const double Window = .5;
    private readonly Queue<(double At, int Cylinder, float Strength)> _events = new();
    private double _angle;

    public double Now { get; private set; }
    public IEnumerable<(double At, int Cylinder, float Strength)> Events => _events;

    public void Clear() => _events.Clear();

    /// <summary>Avance de <paramref name="seconds"/> ; une force nulle note un allumage coupé.</summary>
    public void Advance(SimulatorState state, double[] angles, double seconds)
    {
        Now += seconds;
        if (state.Rpm > 60)
        {
            double speed = state.Rpm * 6, to = _angle + speed * seconds;
            float strength = state.Running && !state.Cut ? (float)(.3 + .7 * state.Load) : 0;
            for (int i = 0; i < angles.Length; i++)
                for (double a = angles[i] + 720 * (Math.Floor((_angle - angles[i]) / 720) + 1); a <= to; a += 720)
                    _events.Enqueue((Now - seconds + (a - _angle) / speed, i, strength));
            _angle = to % 720;
        }
        while (_events.Count > 0 && (_events.Peek().At < Now - Window || _events.Count > 2000)) _events.Dequeue();
    }
}

/// <summary>Une ligne par cylindre ; le présent est à droite.</summary>
public sealed class FiringTimeline : Instrument
{
    private const float Margin = 22;
    protected override string Title => "Allumages";
    protected override string Note(ViewData d) => $"{FiringLog.Window * 1000:0} ms →";

    public override (float Min, float Best) Height(ViewData d, float width) => (Head + d.Angles.Length * 6.5f, Head + d.Angles.Length * 16);

    private float Row(ViewData d) => Inner.Height / Math.Max(1, d.Angles.Length);

    protected override void Back(Graphics g, ViewData d)
    {
        float row = Row(d);
        int step = row < 10 ? 2 : 1;
        for (int i = 0; i < d.Angles.Length; i++)
        {
            float y = Inner.Y + row * (i + .5f);
            g.DrawLine(Theme.Pen(Theme.Grid, 1), Area.X + Margin, y, Area.Right, y);
            if (i % step == 0) Theme.Text(g, $"{i + 1}", Theme.Tiny, Theme.Dim, Area.X + 4, y - 7);
        }
    }

    public override void Live(Graphics g, ViewData d)
    {
        float row = Row(d), width = Area.Width - Margin - 2, mark = Math.Max(3, row * .72f);
        g.SmoothingMode = SmoothingMode.None;
        foreach (var (at, cylinder, strength) in d.Log.Events)
        {
            float x = Area.Right - 2 - (float)((d.Log.Now - at) / FiringLog.Window) * width;
            if (x < Area.X + Margin || cylinder >= d.Angles.Length) continue;
            Color color = strength <= 0 ? Theme.Faint : Canvas3D.Mix(Theme.Red, Theme.Warm, strength);
            g.FillRectangle(Theme.Brush(color), x, Inner.Y + row * (cylinder + .5f) - mark / 2, 2, mark);
        }
        g.SmoothingMode = SmoothingMode.AntiAlias;
    }
}

/// <summary>Ordre d'allumage et écarts entre allumages, en degrés vilebrequin.</summary>
public sealed class FiringOrderPanel : Instrument
{
    protected override string Title => "Ordre d'allumage";
    public override int Rank => 3;

    private static string[] Texts(ViewData d)
    {
        double[] at = [.. d.Angles.Order()];
        int n = at.Length;
        if (n == 0) return [];
        double[] gaps = [.. at.Select((a, i) => (i + 1 < n ? at[i + 1] : at[0] + 720) - a)];
        bool even = gaps.All(gap => Math.Abs(gap - gaps[0]) < .5);
        return [string.Join("-", d.Shape.Order), even ? $"{n} × {gaps[0]:0.#}° réguliers" : string.Join(" ", gaps.Select(gap => $"{gap:0.#}")) + "°"];
    }

    /// <summary>Coupe aux séparateurs pour tenir dans la largeur (chiffres à chasse fixe).</summary>
    private static List<string> Wrap(string text, float width)
    {
        List<string> lines = [];
        int most = Math.Max(8, (int)(width / 6.1));
        while (text.Length > most)
        {
            int cut = text.LastIndexOfAny([' ', '-'], most - 1);
            cut = cut <= 0 ? most : cut + 1;
            lines.Add(text[..cut]);
            text = text[cut..];
        }
        lines.Add(text);
        return lines;
    }

    public override (float Min, float Best) Height(ViewData d, float width)
    {
        float height = Head + Texts(d).Sum(t => Wrap(t, width).Count) * 13;
        return (height, height);
    }

    protected override void Back(Graphics g, ViewData d)
    {
        float y = Inner.Y;
        string[] texts = Texts(d);
        for (int k = 0; k < texts.Length; k++)
            foreach (string line in Wrap(texts[k], Area.Width))
            {
                Theme.Text(g, line, Theme.Mono, k == 0 ? Theme.Ink : Theme.Dim, Area.X, y);
                y += 13;
            }
    }

    public override void Live(Graphics g, ViewData d) { }
}

/// <summary>Position du vilebrequin sur un cycle de 720 degrés, avec les allumages de chaque cylindre.</summary>
public sealed class CrankPanel : Instrument
{
    protected override string Title => "Vilebrequin";
    public override int Rank => 2;

    public override (float Min, float Best) Height(ViewData d, float width) => (Head + 34, Head + 40);

    private float At(double degrees) => Area.X + 6 + (float)(degrees / 720) * (Area.Width - 12);

    protected override void Back(Graphics g, ViewData d)
    {
        float y = Inner.Y + 17;
        g.DrawLine(Theme.Pen(Theme.Line, 2), At(0), y, At(720), y);
        for (int a = 0; a <= 720; a += 90)
        {
            bool major = a % 180 == 0;
            g.DrawLine(Theme.Pen(Theme.Line, 1), At(a), y, At(a), y + (major ? 7 : 4));
            if (major) Theme.Text(g, $"{a}", Theme.Tiny, Theme.Faint, At(a), y + 7, a == 0 ? 0 : a == 720 ? 1 : .5f);
        }
    }

    public override void Live(Graphics g, ViewData d)
    {
        float y = Inner.Y + 17, last = float.MinValue;
        foreach (var (angle, i) in d.Angles.Select((a, i) => (a, i)).OrderBy(p => p.a))
        {
            double since = ((d.Crank - angle) % 720 + 720) % 720;
            Color color = since < 60 && d.State.Rpm > 60 ? Theme.Warm : Theme.Dim;
            float x = At(angle);
            g.FillPolygon(Theme.Brush(color), [new PointF(x - 3.5f, y - 7), new PointF(x + 3.5f, y - 7), new PointF(x, y - 1)]);
            if (x - last < 13) continue;
            Theme.Text(g, $"{i + 1}", Theme.Tiny, color, x, Inner.Y - 3, .5f);
            last = x;
        }
        float cursor = At(d.Crank);
        g.DrawLine(Theme.Pen(Theme.Live, 2), cursor, y - 9, cursor, y + 7);
        Theme.Text(g, $"{d.Crank:000}°", Theme.Mono, Theme.Live, Area.Right, Area.Y, 1);
    }
}
