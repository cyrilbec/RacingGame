namespace RacingGame.Audio;

/// <summary>
/// Moteur entendu de l'habitacle : l'échappement et l'admission passent par l'air et les vitres, le bloc et la distribution par
/// les fixations rigides, qui font sonner la coque. Rend la moyenne et la demi-différence des deux oreilles. Un seul thread.
/// </summary>
internal sealed class EngineCabin
{
    // Résonances d'une coque de course sans isolation : fréquence, surtension, niveau, sens à droite (1 en phase, -1 opposé).
    private static readonly (double Hz, double Q, double Level, double Side)[] Shell =
    [
        (68, 3, .6, .1), (112, 4, 1, -.2), (187, 5, .9, .4), (296, 5, .85, -.5), (455, 6, .9, .6), (735, 6, 1, -.6), (1180, 5, 1, .7), (1960, 4, .9, -.7)
    ];

    private const double StructureLevel = 11;
    private readonly EngineBiquad[] _shell = new EngineBiquad[Shell.Length];
    private EngineBiquad _air, _dc, _boom, _boom2, _boom3, _knockTone, _sideTone;
    private EngineSynthSpec _spec = new();
    private double _previousBlock;

    public double Side { get; private set; }

    public void Configure(EngineSynthSpec spec, int rate)
    {
        _spec = spec;
        for (int i = 0; i < Shell.Length; i++) _shell[i].BandPass(Shell[i].Hz, Shell[i].Q, rate);
        _air.LowPass(spec.CabinHz, .7, rate);
        _sideTone.LowPass(spec.CabinHz, .7, rate);
        _dc.HighPass(30, .7, rate);
        _knockTone.LowPass(2600, .7, rate);
        _boom.Peak(88, 2.0, spec.CabinBoomDb, rate);
        _boom2.Peak(190, 2.6, spec.CabinBoomDb * .75, rate);
        _boom3.Peak(430, 3.0, spec.CabinBoomDb * .5, rate);
    }

    public double Process(double radiated, double side, double intake, double mechanical, double valves, double block, double thump, double charger, double speed)
    {
        // Effort aux fixations : la poussée du bloc, sa variation brusque à chaque allumage, et la distribution.
        double knock = _knockTone.Process(block - _previousBlock) * 14;
        _previousBlock = block;
        // Les efforts d'inertie montent avec le régime : au ralenti la coque sonne peu.
        double force = StructureLevel * ((block * .8 + knock) * (.15 + .85 * speed) + valves * 1.2 * (.3 + .7 * speed)) + thump * .4, center = 0, wide = 0;
        for (int i = 0; i < _shell.Length; i++)
        {
            double y = _shell[i].Process(force) * Shell[i].Level;
            center += y;
            wide += y * Shell[i].Side;
        }
        double air = _air.Process(radiated) * _spec.CabinExhaust * (.55 + .45 * Math.Min(1, speed * 1.4)) + (intake * 1.3 + thump * .15) * .5 + charger * .6 + mechanical * .3;
        Side = _sideTone.Process(side) * .25 * _spec.CabinExhaust + wide * 1.1 * _spec.CabinStructure;
        return _dc.Process(_boom3.Process(_boom2.Process(_boom.Process(air + center * _spec.CabinStructure))));
    }

    public void Clear() => _previousBlock = Side = 0;
}
