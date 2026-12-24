using System.Drawing.Drawing2D;
using System.Numerics;

namespace EngineSound;

/// <summary>Spectre (échelle log) du son joué, avec en superposition le spectre moyen d'un enregistrement de référence.</summary>
public sealed class SpectrumView : Control
{
    public const int Size_ = 8192;
    private const double MinHz = 30, MaxHz = 16000, MinDb = -90;
    private double[]? _live, _reference;

    public SpectrumView()
    {
        DoubleBuffered = true;
        BackColor = Color.FromArgb(18, 20, 24);
        ResizeRedraw = true;
    }

    public void Show(float[] samples) { _live = Spectrum(samples); Invalidate(); }

    /// <summary>Moyenne quadratique des spectres de tout l'enregistrement.</summary>
    public void SetReference(float[] samples)
    {
        double[] sum = new double[Size_ / 2];
        int blocks = 0;
        for (int at = 0; at + Size_ <= samples.Length; at += Size_ / 2, blocks++)
        {
            double[] db = Spectrum(samples.AsSpan(at, Size_).ToArray());
            for (int i = 0; i < sum.Length; i++) sum[i] += Math.Pow(10, db[i] / 10);
        }
        _reference = blocks == 0 ? null : sum.Select(s => 10 * Math.Log10(s / blocks + 1e-20)).ToArray();
        Invalidate();
    }

    private static double[] Spectrum(float[] x)
    {
        Complex[] a = new Complex[Size_];
        for (int i = 0; i < Size_ && i < x.Length; i++) a[i] = x[i] * (0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (Size_ - 1)));
        Calibration.Fft(a);
        return Enumerable.Range(0, Size_ / 2).Select(i => 20 * Math.Log10(a[i].Magnitude / (Size_ / 4) + 1e-10)).ToArray();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using Pen grid = new(Color.FromArgb(45, 50, 60));
        foreach (int hz in new[] { 50, 100, 200, 500, 1000, 2000, 5000, 10000 })
        {
            float x = X(hz);
            g.DrawLine(grid, x, 0, x, Height);
            TextRenderer.DrawText(g, hz >= 1000 ? $"{hz / 1000}k" : hz.ToString(), Font, new Point((int)x + 2, Height - Font.Height - 2), Color.Gray);
        }
        Draw(g, _reference, Color.FromArgb(255, 170, 60));
        Draw(g, _live, Color.FromArgb(80, 200, 255));
        TextRenderer.DrawText(g, _reference is null ? "Spectre (bleu : joué)" : "Spectre (bleu : joué, orange : référence)", Font, new Point(6, 4), Color.Silver);
    }

    private float X(double hz) => (float)(Math.Log(hz / MinHz) / Math.Log(MaxHz / MinHz) * Width);

    private void Draw(Graphics g, double[]? db, Color color)
    {
        if (db is null || Width < 4) return;
        PointF[] points = new PointF[Width / 2];
        for (int p = 0; p < points.Length; p++)
        {
            double from = MinHz * Math.Pow(MaxHz / MinHz, p / (double)points.Length), to = MinHz * Math.Pow(MaxHz / MinHz, (p + 1.0) / points.Length);
            int a = (int)(from * Size_ / LoopSet.Rate), b = Math.Max(a + 1, (int)(to * Size_ / LoopSet.Rate));
            double peak = MinDb;
            for (int i = a; i < b && i < db.Length; i++) peak = Math.Max(peak, db[i]);
            points[p] = new PointF(p * 2, (float)(Math.Clamp(peak / MinDb, 0, 1) * Height));
        }
        using Pen pen = new(color, 1.4f);
        g.DrawLines(pen, points);
    }
}
