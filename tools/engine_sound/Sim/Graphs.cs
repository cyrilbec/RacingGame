using System.Drawing.Drawing2D;
using System.Numerics;

namespace EngineSound.Sim;

/// <summary>Spectre du son joué, de 30 Hz à 8 kHz en échelle logarithmique, avec la fréquence d'allumage.</summary>
public sealed class SpectrumPanel : Instrument
{
    private const int Size = 4096, Columns = 120;
    private const double Low = 30, High = 8000, Floor = -84, Ceiling = -14;
    private readonly Complex[] _bins = new Complex[Size];
    private readonly double[] _window = Enumerable.Range(0, Size).Select(i => .5 - .5 * Math.Cos(2 * Math.PI * i / Size)).ToArray();
    private readonly double[] _level = Enumerable.Repeat(Floor, Columns).ToArray();

    protected override string Title => "Spectre";
    protected override string Note(ViewData d) => "30 Hz – 8 kHz";
    public override bool Grows => true;
    public override (float Min, float Best) Height(ViewData d, float width) => (Head + 70, Head + 130);

    private RectangleF Plot => new(Inner.X, Inner.Y, Inner.Width, Inner.Height - 13);
    private float At(double hz) => Plot.X + (float)(Math.Log(hz / Low) / Math.Log(High / Low)) * Plot.Width;

    protected override void Back(Graphics g, ViewData d)
    {
        g.DrawRectangle(Theme.Pen(Theme.Grid, 1), Plot.X, Plot.Y, Plot.Width, Plot.Height);
        foreach (var (hz, name) in new[] { (50, "50"), (100, "100"), (200, "200"), (500, "500"), (1000, "1k"), (2000, "2k"), (5000, "5k") })
        {
            g.DrawLine(Theme.Pen(Theme.Grid, 1), At(hz), Plot.Y, At(hz), Plot.Bottom);
            Theme.Text(g, name, Theme.Tiny, Theme.Faint, At(hz), Plot.Bottom + 1, .5f);
        }
    }

    /// <summary>Transformée de Fourier rapide en place, sur une taille puissance de deux.</summary>
    private static void Fft(Complex[] x)
    {
        for (int i = 1, j = 0; i < x.Length; i++)
        {
            int bit = x.Length >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j |= bit;
            if (i < j) (x[i], x[j]) = (x[j], x[i]);
        }
        for (int length = 2; length <= x.Length; length <<= 1)
        {
            Complex turn = Complex.FromPolarCoordinates(1, -2 * Math.PI / length);
            for (int start = 0; start < x.Length; start += length)
            {
                Complex w = Complex.One;
                for (int k = start; k < start + length / 2; k++, w *= turn)
                {
                    Complex a = x[k], b = x[k + length / 2] * w;
                    (x[k], x[k + length / 2]) = (a + b, a - b);
                }
            }
        }
    }

    /// <summary>Niveau de chaque colonne, en dB ; la retombée est freinée pour rester lisible.</summary>
    private void Analyze(float[] sound)
    {
        int from = sound.Length - Size;
        for (int i = 0; i < Size; i++) _bins[i] = sound[from + i] * _window[i];
        Fft(_bins);
        double perHz = (double)Size / AudioOut.Rate;
        for (int c = 0; c < Columns; c++)
        {
            double a = Low * Math.Pow(High / Low, c / (double)Columns) * perHz, b = Low * Math.Pow(High / Low, (c + 1.0) / Columns) * perHz, power = 0;
            if (b - a < 1)
            {
                // Dans les graves une colonne est plus fine qu'une raie : on interpole.
                int k = (int)a;
                double t = a - k;
                power = _bins[k].Magnitude * (1 - t) + _bins[k + 1].Magnitude * t;
            }
            else
                for (int k = (int)a; k < b; k++) power = Math.Max(power, _bins[k].Magnitude);
            double db = 20 * Math.Log10(4 * power / Size + 1e-9);
            _level[c] = Math.Max(Math.Clamp(db, Floor, Ceiling), _level[c] - 2.4);
        }
    }

    public override void Live(Graphics g, ViewData d)
    {
        Analyze(d.Sound);
        RectangleF plot = Plot;
        PointF[] line = new PointF[Columns + 2];
        for (int c = 0; c < Columns; c++)
            line[c + 1] = new PointF(plot.X + (c + .5f) * plot.Width / Columns, plot.Bottom - (float)((_level[c] - Floor) / (Ceiling - Floor)) * plot.Height);
        line[0] = new PointF(plot.X, plot.Bottom);
        line[^1] = new PointF(plot.Right, plot.Bottom);
        g.SmoothingMode = SmoothingMode.None;
        g.FillPolygon(Theme.Brush(Color.FromArgb(44, Theme.Live)), line);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.DrawLines(Theme.Pen(Theme.Live, 1.3f), line[1..^1]);
        double firing = d.State.Rpm / 120 * d.Angles.Length;
        if (firing is <= Low or >= High) return;
        float x = At(firing);
        g.DrawLine(Theme.Pen(Color.FromArgb(160, Theme.Warm), 1), x, plot.Y, x, plot.Bottom);
        Theme.Text(g, $"allumage {firing:0} Hz", Theme.Tiny, Theme.Warm, plot.Right - 3, plot.Y + 2, 1);
    }
}

/// <summary>Régime en fonction de la vitesse : une droite par rapport, le point courant et sa trace.</summary>
public sealed class RatioGraph : Instrument
{
    private readonly Queue<(double Speed, double Rpm)> _trail = new();

    protected override string Title => "Régime × vitesse";
    protected override string Note(ViewData d) => $"{d.Ratios.Length} rapports";
    public override bool Grows => true;
    public override (float Min, float Best) Height(ViewData d, float width) => (Head + 90, Head + 150);

    private RectangleF Plot => new(Inner.X, Inner.Y + 2, Inner.Width, Inner.Height - 15);
    private static double TopSpeed(ViewData d) => d.Ratios.Length > 0 ? d.Speed(d.Ratios.Length, d.TopRpm) : 300;
    private PointF At(ViewData d, double speed, double rpm) =>
        new(Plot.X + (float)Math.Clamp(speed / TopSpeed(d), 0, 1) * Plot.Width, Plot.Bottom - (float)Math.Clamp(rpm / d.TopRpm, 0, 1) * Plot.Height);

    protected override void Back(Graphics g, ViewData d)
    {
        g.DrawRectangle(Theme.Pen(Theme.Grid, 1), Plot.X, Plot.Y, Plot.Width, Plot.Height);
        float red = At(d, 0, d.RedZone).Y, top = Plot.Y;
        g.FillRectangle(Theme.Brush(Color.FromArgb(28, Theme.Red)), Plot.X, top, Plot.Width, red - top);
        for (int gear = 1; gear <= d.Ratios.Length; gear++)
        {
            PointF end = At(d, d.Speed(gear, d.TopRpm), d.TopRpm);
            g.DrawLine(Theme.Pen(Theme.Line, 1), At(d, 0, 0), end);
            Theme.Text(g, $"{gear}", Theme.Tiny, Theme.Dim, Math.Min(end.X, Plot.Right - 4), Plot.Y + 1, .5f);
        }
        Theme.Text(g, $"{TopSpeed(d):0} km/h →", Theme.Tiny, Theme.Faint, Plot.Right, Plot.Bottom + 1, 1);
        Theme.Text(g, "0", Theme.Tiny, Theme.Faint, Plot.X, Plot.Bottom + 1);
    }

    public override void Live(Graphics g, ViewData d)
    {
        SimulatorState s = d.State;
        double speed = s.Speed * 3.6;
        if (s.Gear > 0 && s.Gear <= d.Ratios.Length)
            g.DrawLine(Theme.Pen(Color.FromArgb(170, Theme.Live), 1.6f), At(d, 0, 0), At(d, d.Speed(s.Gear, d.TopRpm), d.TopRpm));
        _trail.Enqueue((speed, s.Rpm));
        while (_trail.Count > 90) _trail.Dequeue();
        if (_trail.Count > 1) g.DrawLines(Theme.Pen(Color.FromArgb(110, Theme.Warm), 1.4f), _trail.Select(p => At(d, p.Speed, p.Rpm)).ToArray());
        PointF here = At(d, speed, s.Rpm);
        g.FillEllipse(Theme.Brush(Theme.Warm), here.X - 4, here.Y - 4, 8, 8);
    }
}

/// <summary>Forme d'onde du son joué, calée sur un passage par zéro montant pour rester immobile.</summary>
public sealed class WaveStrip
{
    private PointF[] _line = [];
    private double _gain = 1;

    public static void Back(Graphics g, RectangleF area)
    {
        float middle = area.Y + 12 + (area.Height - 12) / 2;
        g.DrawLine(Theme.Pen(Theme.Grid, 1), area.X, middle, area.Right, middle);
        Theme.Text(g, "Signal", Theme.Tiny, Theme.Faint, area.X, area.Y);
    }

    /// <summary>Dernier départ possible où le signal lissé remonte à travers zéro.</summary>
    private static int Trigger(float[] sound, int length)
    {
        int latest = sound.Length - length;
        double Smooth(int i)
        {
            double sum = 0;
            for (int k = i - 31; k <= i; k++) sum += sound[k];
            return sum;
        }
        double after = Smooth(latest);
        for (int i = latest - 1; i > Math.Max(32, latest - 3000); i--)
        {
            double before = Smooth(i);
            if (before < 0 && after >= 0) return i;
            after = before;
        }
        return latest;
    }

    public void Live(Graphics g, RectangleF area, ViewData d)
    {
        // Deux cycles du moteur, bornés pour rester lisibles.
        double seconds = Math.Clamp(240 / Math.Max(1, d.State.Rpm), .018, .08);
        int length = (int)(seconds * AudioOut.Rate), start = Trigger(d.Sound, length), points = Math.Max(2, (int)(area.Width / 2.5f));
        double peak = .02;
        for (int i = start; i < start + length; i++) peak = Math.Max(peak, Math.Abs(d.Sound[i]));
        // Le gain baisse d'un coup, pour ne pas écrêter le tracé, et remonte doucement.
        _gain = Math.Min(.95 / peak, _gain + (.95 / peak - _gain) * .15);
        if (_line.Length != points) _line = new PointF[points];
        for (int k = 0; k < points; k++)
        {
            int a = start + (int)((long)k * length / points), b = Math.Max(a + 1, start + (int)((long)(k + 1) * length / points));
            double sum = 0;
            for (int i = a; i < b; i++) sum += d.Sound[i];
            float v = (float)Math.Clamp(sum / (b - a) * _gain, -1, 1);
            // Les étiquettes occupent le haut de la bande.
            _line[k] = new PointF(area.X + k * area.Width / (points - 1), area.Y + 12 + (area.Height - 12) / 2 * (1 - v));
        }
        g.DrawLines(Theme.Pen(Theme.Ink, 1), _line);
        Theme.Text(g, $"{seconds * 1000:0} ms  ×{_gain:0.0}", Theme.Tiny, Theme.Faint, area.Right, area.Y, 1);
    }
}
