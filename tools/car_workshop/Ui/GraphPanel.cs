using EngineSound.Sim;
using RacingGame.Host.Workshop;

namespace CarWorkshop.Ui;

/// <summary>Trois courbes : consigne des dernières secondes, consigne selon l'appui latéral, spectre. Orange : A ; vert : B.</summary>
public sealed class GraphPanel : Control
{
    private const float TraceSeconds = 8;
    private const int Bins = 60;
    private readonly Session _session;
    public Result[] A = [], B = [];

    public GraphPanel(Session session)
    {
        _session = session;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Back;
    }

    private static Color Of(int slot) => slot == 0 ? Theme.Warm : Theme.Live;

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        Theme.Prepare(g);
        float scale = DeviceDpi / 96f, wide = Width / scale, high = Height / scale, third = (wide - 40) / 3;
        g.ScaleTransform(scale, scale);
        WorkshopPoint[] points = [.. _session.Points];
        Trace(g, new(10, 26, third, high - 46), points);
        Load(g, new(20 + third, 26, third, high - 46), points);
        Spectrum(g, new(30 + 2 * third, 26, third, high - 46), points);
    }

    private static void Frame(Graphics g, RectangleF at, string title, string x, float most, string unit)
    {
        g.DrawRectangle(Theme.Pen(Theme.Line, 1), at.X, at.Y, at.Width, at.Height);
        Theme.Text(g, title, Theme.Head, Theme.Ink, at.X, at.Y - 18);
        Theme.Text(g, $"{Report.Show(most, most < 1 ? 2 : 1)} {unit}", Theme.Small, Theme.Faint, at.Right, at.Y - 17, 1);
        Theme.Text(g, x, Theme.Small, Theme.Faint, at.Right, at.Bottom + 3, 1);
    }

    private void Trace(Graphics g, RectangleF at, WorkshopPoint[] points)
    {
        float most = 2;
        foreach (WorkshopPoint p in points) most = Math.Max(most, Math.Abs(p.Output));
        Frame(g, at, "Consigne à la base", $"{TraceSeconds:0} dernières secondes", most, "N·m");
        float middle = at.Y + at.Height / 2;
        g.DrawLine(Theme.Pen(Theme.Grid, 1), at.X, middle, at.Right, middle);
        if (points.Length < 2) { Theme.Text(g, "Roule pour voir le couple en direct.", Theme.Small, Theme.Faint, at.X + at.Width / 2, middle - 20, .5f); return; }
        // Une colonne par pixel : du plus bas au plus haut, les pics restent visibles.
        float end = points[^1].Time;
        int first = Array.FindIndex(points, p => p.Time >= end - TraceSeconds), columns = (int)at.Width;
        float low = float.MaxValue, high = float.MinValue;
        int column = -1;
        for (int i = first; i < points.Length; i++)
        {
            int c = (int)((points[i].Time - end + TraceSeconds) / TraceSeconds * (columns - 1));
            if (c != column && column >= 0)
            {
                Draw(column, points[i - 1]);
                (low, high) = (points[i - 1].Output, points[i - 1].Output);
            }
            column = c;
            (low, high) = (Math.Min(low, points[i].Output), Math.Max(high, points[i].Output));
        }

        void Draw(int c, WorkshopPoint p) => g.FillRectangle(Theme.Brush(_session.Blind ? Theme.Blue : Of((int)p.Slot)), at.X + c, middle - high / most * at.Height / 2, 1.5f, Math.Max(1.5f, (high - low) / most * at.Height / 2));
    }

    private void Load(Graphics g, RectangleF at, WorkshopPoint[] points)
    {
        Curve?[] bench = [Limit(A), Limit(B)];
        float most = 2, side = 1.2f;
        foreach (Curve? curve in bench)
            if (curve is not null) (most, side) = (Math.Max(most, curve.Y.Max(MathF.Abs)), Math.Max(side, curve.X.Max()));
        foreach (WorkshopPoint p in points) if (p.Speed > 12) (most, side) = (Math.Max(most, Math.Abs(p.Output)), Math.Max(side, Math.Abs(p.Ay)));
        Frame(g, at, "Consigne selon l'appui", "accélération latérale (g) : trait, banc ; points, piste", most, "N·m");
        for (int slot = 0; slot < 2; slot++)
        {
            Color color = _session.Blind ? Theme.Blue : Of(slot);
            // Piste : consigne moyenne par tranche d'appui, gauche et droite réunies.
            float[] sum = new float[Bins];
            int[] count = new int[Bins];
            foreach (WorkshopPoint p in points)
            {
                if ((int)p.Slot != slot || p.Speed < 12) continue;
                int bin = Math.Min(Bins - 1, (int)(Math.Abs(p.Ay) / side * Bins));
                (sum[bin], count[bin]) = (sum[bin] - p.Output * MathF.Sign(p.Ay), count[bin] + 1);
            }
            for (int i = 0; i < Bins; i++)
                if (count[i] > 40) g.FillEllipse(Theme.Brush(color), at.X + (i + .5f) / Bins * at.Width - 2.5f, at.Bottom - Math.Clamp(sum[i] / count[i] / most, 0, 1) * at.Height - 2.5f, 5, 5);
            if (bench[slot] is { } curve && !_session.Blind) Line(g, at, curve.X, [.. curve.Y.Select(y => -y)], side, most, color, 25);
        }
    }

    private static Curve? Limit(Result[] results) => results.FirstOrDefault(r => r.Trial == "limite")?.Curve;

    private void Spectrum(Graphics g, RectangleF at, WorkshopPoint[] points)
    {
        const float MostHz = 150;
        (float[] Rms, float StepHz)?[] spectra = [null, null];
        float most = .02f;
        for (int slot = 0; slot < 2; slot++)
        {
            // Le dernier passage d'un seul tenant de ce réglage, sur six secondes au plus.
            int end = Array.FindLastIndex(points, p => (int)p.Slot == slot && p.Speed > 5);
            if (end < 0) continue;
            int start = end;
            while (start > 0 && (int)points[start - 1].Slot == slot && points[start - 1].Speed > 5 && end - start < 6 * _session.Rate) start--;
            if (end - start < _session.Rate) continue;
            var found = Signals.Spectrum([.. points[start..end].Select(p => p.Output)], _session.Rate);
            spectra[slot] = found;
            for (int i = 0; i < found.Rms.Length; i++) if (i * found.StepHz is > 4 and < MostHz) most = Math.Max(most, found.Rms[i]);
        }
        Frame(g, at, "Vibrations", $"fréquence, 0 à {MostHz:0} Hz", most, "N·m eff.");
        for (int slot = 0; slot < 2; slot++)
            if (spectra[slot] is { } spectrum) Line(g, at, [.. spectrum.Rms.Select((_, i) => i * spectrum.StepHz)], spectrum.Rms, MostHz, most, _session.Blind ? Theme.Blue : Of(slot), 1);
        if (spectra[0] is null && spectra[1] is null) Theme.Text(g, "Une seconde de roulage par réglage suffit.", Theme.Small, Theme.Faint, at.X + at.Width / 2, at.Y + at.Height / 2 - 20, .5f);
    }

    private static void Line(Graphics g, RectangleF at, float[] x, float[] y, float mostX, float mostY, Color color, int every)
    {
        List<PointF> line = [];
        for (int i = 0; i < x.Length && x[i] <= mostX; i += every)
            line.Add(new(at.X + Math.Clamp(x[i] / mostX, 0, 1) * at.Width, at.Bottom - Math.Clamp(y[i] / mostY, 0, 1) * at.Height));
        if (line.Count > 1) g.DrawLines(Theme.Pen(color, 1.75f), line.ToArray());
    }
}
