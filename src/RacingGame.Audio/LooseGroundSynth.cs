namespace RacingGame.Audio;

/// <summary>Une roue sur un sol meuble : glissement (m/s), charge de 0 à 1,5, et part du contact sur l'herbe, le gravier, le sable ou la terre.</summary>
internal readonly record struct SoilContact(double SlideMps, double Load01, double Grass01, double Gravel01, double Sand01);

/// <summary>
/// Une roue sur un sol meuble : les cailloux du gravier frappent un à un le pneu et le plancher, l'herbe souffle et cogne sur ses
/// bosses, le sable étouffe tout. Rien n'est joué en boucle : chaque grain est tiré au hasard, au rythme de la vitesse.
/// </summary>
internal sealed class LooseGroundSynth
{
    private const int Grains = 10;
    private readonly int _rate;
    private readonly double[] _a1 = new double[Grains], _a2 = new double[Grains], _y1 = new double[Grains], _y2 = new double[Grains];
    private readonly ModalBank _floor;
    private EngineBiquad _grass, _sand, _crunch;
    private EngineNoise _noise;
    private int _slot;
    private double _dust, _sway, _live;

    public LooseGroundSynth(int rate, uint seed)
    {
        _rate = rate;
        _noise = new EngineNoise(seed);
        _floor = new ModalBank(rate, (61, .045, 1), (104, .035, .8), (183, .02, .5));
        _grass.BandPass(2100, .45, rate);
        _sand.LowPass(850, .6, rate);
        _crunch.BandPass(1500, .5, rate);
    }

    public double Structure { get; private set; }

    public void Clear()
    {
        Array.Clear(_y1);
        Array.Clear(_y2);
        _floor.Clear();
        (_dust, _sway, _live, Structure) = (0, 0, 0, 0);
    }

    public double Step(in SoilContact w, double level, double speedMps)
    {
        double moving = speedMps + .6 * w.SlideMps, pace = Math.Min(2, moving / 25), load = level * w.Load01, loose = w.Gravel01 + w.Grass01 + w.Sand01;
        if (loose * load * pace > 1e-4) _live = .3 * _rate;
        else if (--_live < 0) { Structure = 0; return 0; }

        // Cailloux projetés : beaucoup de petits, quelques gros.
        double chance = _noise.Unit();
        if (chance < (900 * w.Gravel01 + 90 * w.Sand01) * pace / _rate)
        {
            double size = Math.Pow(_noise.Unit(), 3), hz = 380 * Math.Pow(10, 1.05 * _noise.Unit()) * (1.3 - .5 * size), seconds = .0025 + .009 * size;
            double r = Math.Exp(-1 / (seconds * _rate)), a = 2 * Math.PI * Math.Min(hz, .4 * _rate) / _rate, hit = load * (.05 + .34 * size) * Math.Sqrt(pace);
            _slot = (_slot + 1) % Grains;
            (_a1[_slot], _a2[_slot], _y2[_slot]) = (2 * r * Math.Cos(a), -r * r, 0);
            _y1[_slot] = hit * Math.Sin(a);
            _dust = Math.Min(1.5, _dust + 1.2 * hit);
        }
        double stones = 0;
        for (int i = 0; i < Grains; i++)
        {
            double y = _a1[i] * _y1[i] + _a2[i] * _y2[i];
            _y2[i] = _y1[i];
            _y1[i] = Math.Abs(y) < 1e-12 ? 0 : y;
            stones += y;
        }
        _dust *= 1 - 260.0 / _rate;
        double white = _noise.Next();
        _sway += (_noise.Next() - _sway) * Math.Min(.5, 6 * moving / _rate);
        double uneven = Math.Clamp(1 + 9 * _sway, .2, 2.5);
        double blades = _grass.Process(white) * w.Grass01 * load * pace * uneven * .4;
        double sand = _sand.Process(white) * (w.Sand01 + .5 * w.Gravel01) * load * pace * uneven * .22;
        double crunch = _crunch.Process(white * _dust) * .5;

        // Bosses du terrain : la caisse talonne, environ tous les mètres.
        double bump = _noise.Unit() < loose * moving / 1.1 / _rate ? load * Math.Min(1.3, pace) * _noise.Unit() : 0;
        Structure = _floor.Process(bump * .3) + .35 * stones;
        return stones * .8 + crunch + blades + sand;
    }
}
