namespace RacingGame.Audio;

/// <summary>
/// Une roue sur les dents d'un vibreur : chaque dent frappe le pneu, d'autant plus sec que la voiture va vite, et la carcasse, la
/// jante puis la suspension sonnent. La hauteur entendue est vitesse / pas des dents. Sert aussi au méplat, une dent par tour de roue.
/// </summary>
internal sealed class KerbSynth
{
    /// <summary>Longueur de l'arête d'une dent vue par le pneu, en mètres : elle donne la durée du choc.</summary>
    private const double EdgeMeters = .035, PatchMeters = .15, TireRadius = .34;
    private readonly int _rate;
    private readonly ModalBank _tire;
    private EngineBiquad _slapTone;
    private EngineNoise _noise;
    private double _tooth, _next = 1, _turn, _slap;
    private double _force, _left, _length = 1, _low;

    public KerbSynth(int rate, uint seed)
    {
        _rate = rate;
        _noise = new EngineNoise(seed);
        _tire = new ModalBank(rate, (78, .03, .16), (134, .026, .24), (217, .02, .32), (352, .013, .34), (585, .009, .34), (990, .006, .32), (1720, .0035, .28));
        _slapTone.HighPass(700, .7, rate);
    }

    /// <summary>Part grave, transmise par la suspension à la caisse.</summary>
    public double Structure { get; private set; }

    public void Clear()
    {
        (_tooth, _turn, _slap, _force, _left, _low, Structure) = (0, 0, 0, 0, 0, 0, 0);
        _tire.Clear();
    }

    public double Step(in TireSoundState w, double level, double speedMps)
    {
        double on = level * w.Kerb01 * w.Load01;
        if (on > .001 && speedMps > .3)
        {
            _tooth += speedMps / Math.Max(.05, w.KerbPitchMeters) / _rate;
            if (_tooth >= _next)
            {
                // Dents posées et usées à la main : jamais tout à fait régulières.
                _next = 1 + .05 * _noise.Next();
                _tooth = 0;
                // Des dents plus serrées que l'empreinte du pneu se lissent sous lui.
                double wrapped = Math.Min(1, w.KerbPitchMeters / PatchMeters);
                Hit(on * wrapped * wrapped * Math.Clamp(w.KerbHeightMeters / .008, .3, 3) * (1 + .22 * _noise.Next()), speedMps);
            }
        }
        double rolling = Math.Max(0, speedMps - w.SlideMps);
        if (w.FlatSpotMm > .05 && rolling > 1)
        {
            _turn += rolling / (2 * Math.PI * TireRadius) / _rate;
            if (_turn >= 1)
            {
                _turn -= 1;
                Hit(.5 * level * Math.Min(1.5, w.FlatSpotMm) * w.Load01 * w.Paved01, rolling);
            }
        }

        double blow = 0;
        if (_left > 0)
        {
            blow = _force * (1 - Math.Cos(2 * Math.PI * _left / _length));
            _left -= 1;
        }
        double carcass = _tire.Process(blow);
        _slap *= 1 - 400.0 / _rate;
        double slap = _slap > 1e-5 ? _slapTone.Process(_noise.Next() * _slap) : 0;
        _low += (carcass - _low) * 2 * Math.PI * 420 / _rate;
        Structure = _low;
        return carcass + slap;
    }

    private void Hit(double strength, double speedMps)
    {
        double hard = speedMps / (speedMps + 12);
        _length = Math.Clamp(EdgeMeters / speedMps, .0003, .02) * _rate;
        _left = _length;
        _force = strength * hard / _length;
        _slap = Math.Max(_slap, .16 * strength * hard * hard);
    }
}
