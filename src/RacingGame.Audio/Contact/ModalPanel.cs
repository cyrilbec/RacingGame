namespace RacingGame.Audio;

/// <summary>Plaque : module d'Young (Pa), masse volumique (kg/m³), épaisseur (m) et facteur de perte, fixations comprises.</summary>
public readonly record struct PlateMaterial(double YoungPa, double Density, double ThicknessM, double Loss)
{
    private const double Poisson = .3;
    public double SurfaceMass => Density * ThicknessM;
    /// <summary>Raideur de flexion (N·m).</summary>
    public double Bending => YoungPa * ThicknessM * ThicknessM * ThicknessM / (12 * (1 - Poisson * Poisson));
    /// <summary>Vitesse moyenne d'une grande plaque par newton appliqué en un point (m/s/N).</summary>
    public double Mobility => 1 / (8 * Math.Sqrt(Bending * SurfaceMass));
}

/// <summary>Une résonance : fréquence (Hz), amortissement réduit, masse mise en mouvement (kg) et aire qui rayonne (m²).</summary>
internal readonly record struct Mode(double Hz, double Damping, double MassKg, double AreaM2);

/// <summary>
/// Pièce qui vibre : une force entre (N), la pression rendue à un mètre sort (Pa). Les fréquences, la durée et le niveau viennent des
/// dimensions et du matériau (plaque mince appuyée sur ses bords), pas d'un réglage. Se tait seule, ne coûte rien au repos.
/// </summary>
internal sealed class ModalPanel
{
    private const double AirDensity = 1.2, SoundSpeed = 343, HighestHz = 9000, Asleep = 1e-9, Floor = 1e-20;
    // Floor : évite les nombres dénormaux, très lents, quand une résonance s'éteint avant les autres.
    private const int Check = 256;
    private readonly double[] _cos, _sin, _push, _heard, _re, _im;
    private int _check;
    private bool _awake;

    private ModalPanel(int count) => (_cos, _sin, _push, _heard, _re, _im) =
        (new double[count], new double[count], new double[count], new double[count], new double[count], new double[count]);

    /// <summary>Vitesse de vibration (m/s), somme des résonances.</summary>
    public double Velocity { get; private set; }

    /// <summary>
    /// Plaque de <paramref name="a"/> par <paramref name="b"/> mètres. Ses centaines de modes sont représentés par
    /// <paramref name="count"/> d'entre eux, répartis sur l'échelle des hauteurs, qui portent l'énergie de leurs voisins.
    /// <paramref name="curvatureHz"/> : raideur ajoutée par le galbe, qui remonte les modes graves.
    /// </summary>
    public static ModalPanel Plate(int rate, in PlateMaterial m, double a, double b, double curvatureHz, int count, uint seed)
    {
        double wave = .5 * Math.PI * Math.Sqrt(m.Bending / m.SurfaceMass), top = Math.Min(HighestHz, .4 * rate);
        List<double> all = [];
        for (int i = 1; i < 200; i++)
            for (int j = 1; j < 200; j++)
            {
                double flat = wave * (i * i / (a * a) + j * j / (b * b)), hz = Math.Sqrt(flat * flat + curvatureHz * curvatureHz);
                if (hz > top) break;
                all.Add(hz);
            }
        all.Sort();
        if (all.Count == 0) all.Add(Math.Min(wave / (a * a) + wave / (b * b), top));
        EngineNoise dice = new(seed);
        double area = a * b, modal = m.SurfaceMass * area / 4, coincidence = SoundSpeed * SoundSpeed / (2 * Math.PI) * Math.Sqrt(m.SurfaceMass / m.Bending);
        double step = Math.Pow(Math.Max(all[^1] / all[0], 1.0001), 1.0 / count);
        List<(double Hz, int Stands)> kept = [];
        int at = 0;
        for (double edge = all[0] * step; at < all.Count; edge *= step)
        {
            int from = at;
            while (at < all.Count && all[at] <= edge * 1.000001) at++;
            if (at > from) kept.Add((all[from + (int)(dice.Unit() * (at - from - 1) + .5)], at - from));
        }
        ModalPanel panel = new(kept.Count);
        for (int k = 0; k < kept.Count; k++)
        {
            var (hz, stands) = kept[k];
            // Sous la fréquence de coïncidence, seuls les bords d'une plaque rayonnent : une tôle fine sonne donc surtout dans l'aigu.
            double radiation = hz >= coincidence ? 1
                : Math.Min(1, 2 * (a + b) * SoundSpeed / (coincidence * Math.PI * Math.PI * area) * Math.Sqrt(hz / coincidence));
            // Point frappé : jamais sur un ventre de tous les modes à la fois.
            double shape = (.35 + .65 * dice.Unit()) * (dice.Next() < 0 ? -1 : 1);
            // Un mode qui en porte beaucoup d'autres s'élargit : leurs notes serrées se fondent en un souffle.
            panel.Tune(k, rate, hz, .5 * m.Loss * (1 + Math.Min(3, .15 * (stands - 1))), shape / modal, area * radiation, Math.Sqrt(stands));
        }
        return panel;
    }

    /// <summary>Pièce décrite mode par mode ; chaque aire rayonne comme un piston de même surface.</summary>
    public static ModalPanel Of(int rate, params ReadOnlySpan<Mode> modes)
    {
        ModalPanel panel = new(modes.Length);
        for (int k = 0; k < modes.Length; k++)
        {
            Mode m = modes[k];
            double size = 2 * Math.PI * m.Hz / SoundSpeed * Math.Sqrt(m.AreaM2 / Math.PI), radiation = size * size / (1 + size * size);
            panel.Tune(k, rate, m.Hz, m.Damping, 1 / m.MassKg, m.AreaM2 * radiation, 1);
        }
        return panel;
    }

    private void Tune(int k, int rate, double hz, double damping, double push, double radiatingArea, double stands)
    {
        double w = 2 * Math.PI * hz / rate, r = Math.Exp(-damping * w);
        (_cos[k], _sin[k]) = (r * Math.Cos(w), r * Math.Sin(w));
        _push[k] = push / rate;
        // Puissance rayonnée ρ·c·S·σ·v², répartie sur une sphère d'un mètre.
        _heard[k] = AirDensity * SoundSpeed * Math.Sqrt(radiatingArea / (4 * Math.PI)) * stands;
    }

    public void Clear()
    {
        Array.Clear(_re);
        Array.Clear(_im);
        (_awake, Velocity) = (false, 0);
    }

    public double Step(double force)
    {
        if (!_awake)
        {
            if (Math.Abs(force) < 1e-6) return 0;
            (_awake, _check) = (true, Check);
        }
        double pressure = 0, speed = 0;
        for (int k = 0; k < _re.Length; k++)
        {
            double re = _re[k] * _cos[k] - _im[k] * _sin[k] + force * _push[k] + Floor;
            _im[k] = _re[k] * _sin[k] + _im[k] * _cos[k];
            _re[k] = re;
            speed += re;
            pressure += re * _heard[k];
        }
        Velocity = speed;
        if (--_check < 0)
        {
            _check = Check;
            double most = 0;
            for (int k = 0; k < _re.Length; k++) most = Math.Max(most, Math.Abs(_re[k]) + Math.Abs(_im[k]));
            if (most < Asleep && Math.Abs(force) < 1e-6) Clear();
        }
        return pressure;
    }
}

/// <summary>Bruit coloré de niveau efficace 1 : un passe-bande dont le gain compense la largeur.</summary>
internal struct BandNoise
{
    private EngineBiquad _band;
    private double _gain;

    public void Tune(double hz, double q, int rate)
    {
        _band.BandPass(hz, q, rate);
        // Bruit uniforme sur [-1, 1] : puissance 1/3 étalée jusqu'à la moitié de la cadence.
        _gain = 1 / Math.Sqrt(Math.Max(1e-6, .5 * Math.PI * hz / q / (.5 * rate) / 3));
    }

    public double Next(double white) => _gain * _band.Process(white);
}
