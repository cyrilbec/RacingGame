using RacingGame.Physics.Contracts;

namespace RacingGame.Audio;

/// <summary>Carrosserie, structure, obstacle et débris sous les contacts de la physique, en pascals à un mètre.</summary>
internal sealed class BodyContactSound
{
    private const int Sides = 6, Obstacles = 8;
    /// <summary>Part de la force d'un choc qui fait vibrer la coque ; le reste ralentit la voiture entière (estimation).</summary>
    private const double ShellShare = .1;
    private readonly BodyAcoustics _body;
    private readonly ContactSoundSpec _spec;
    private readonly CrushZone[] _zones = new CrushZone[Sides];
    private readonly ModalPanel?[] _obstacles = new ModalPanel?[Obstacles];
    private readonly double[] _shaking = new double[Obstacles];
    private readonly ModalPanel _shell;
    private readonly DebrisSound _debris;
    private readonly double _slowAlpha;
    private double _slow;

    public BodyContactSound(int rate, BodyAcoustics body, ContactSoundSpec spec)
    {
        (_body, _spec) = (body, spec);
        // Avant, arrière, gauche, droite, plancher, toit.
        (double Width, double Height)[] sizes = [(1.6, .6), (1.6, .6), (1.3, .7), (1.3, .7), (2.2, 1.5), (1.2, 1.1)];
        for (int i = 0; i < Sides; i++) _zones[i] = new CrushZone(rate, spec, sizes[i].Width, sizes[i].Height, (uint)(4801 + 977 * i));
        for (int i = 0; i < Obstacles; i++)
        {
            ObstacleAcoustics o = ObstacleAcoustics.Of((ImpactMaterial)i);
            _obstacles[i] = ModalPanel.Plate(rate, o.Plate, o.LengthM, o.HeightM, o.CurvatureHz, 36, (uint)(7001 + 131 * i));
        }
        // Coque et arceau : premiers modes d'une caisse de course, chacun entraînant une part de sa masse.
        double mass = body.MassKg;
        _shell = ModalPanel.Of(rate, new(31, .16, .30 * mass, 2.5), new(47, .14, .22 * mass, 2.2), new(73, .12, .16 * mass, 2), new(108, .1, .11 * mass, 1.8),
            new(162, .085, .08 * mass, 1.7), new(238, .07, .06 * mass, 1.6), new(355, .06, .045 * mass, 1.5), new(520, .05, .035 * mass, 1.4), new(760, .045, .027 * mass, 1.2));
        _debris = new DebrisSound(rate);
        _slowAlpha = 2 * Math.PI * 12 / rate;
    }

    /// <summary>Part du son portée par la structure : on la ressent dans l'habitacle plus qu'on ne l'entend dehors.</summary>
    public double Structure { get; private set; }
    /// <summary>De -1 (droite de la voiture) à 1 (gauche) : côté du dernier contact.</summary>
    public double Side { get; private set; }

    public void Clear()
    {
        foreach (CrushZone zone in _zones) zone.Clear();
        foreach (ModalPanel? obstacle in _obstacles) obstacle?.Clear();
        _shell.Clear();
        _debris.Clear();
        (_slow, Structure, Side) = (0, 0, 0);
    }

    /// <summary>Un contact d'un pas de la physique, long de <paramref name="samples"/> échantillons.</summary>
    public void Touch(in BodyContactSample c, ImpactMaterial material, int samples, double stepsPerSecond)
    {
        double impulse = Clean(c.NormalImpulseNs, 1e5), closing = Clean(c.ClosingMps, 120), slide = Clean(c.SlideMps, 120);
        if (impulse <= 0) return;
        double energy = .5 * impulse * closing, elastic = _body.ElasticEnergyJ[(int)c.Zone];
        _zones[SideOf(c.Zone)].Touch(energy, closing, impulse * stepsPerSecond, slide, _body.CrushForceN[(int)c.Zone], elastic, material, samples);
        if (energy > elastic) _debris.Throw(energy - elastic);
        Side = Math.Clamp(Clean(Math.Abs(c.LocalPointMeters.Y), 2) * Math.Sign(c.LocalPointMeters.Y), -1, 1);
    }

    private static int SideOf(DamageZone zone) => zone switch
    {
        DamageZone.Front or DamageZone.FrontLeft or DamageZone.FrontRight => 0,
        DamageZone.Rear or DamageZone.RearLeft or DamageZone.RearRight => 1,
        DamageZone.Left => 2,
        DamageZone.Right => 3,
        DamageZone.Floor => 4,
        _ => 5
    };

    /// <summary>Un échantillon entendu dehors ; <see cref="Structure"/> donne la part transmise par la coque.</summary>
    public double Step()
    {
        double sound = 0, force = 0;
        Array.Clear(_shaking);
        foreach (CrushZone zone in _zones)
        {
            if (!zone.Active) continue;
            sound += zone.Step(_shell.Velocity);
            force += zone.Force;
            _shaking[(int)zone.Material] += zone.Shaking;
        }
        for (int i = 0; i < Obstacles; i++) sound += _obstacles[i]!.Step(_shaking[i]);
        // La coque répond aux variations de la force, pas à son palier.
        _slow += (force - _slow) * _slowAlpha;
        Structure = _spec.Crush * _shell.Step(ShellShare * (force - _slow));
        return sound + Structure + _spec.Debris * _debris.Step();
    }

    private static double Clean(double x, double most) => double.IsFinite(x) ? Math.Clamp(x, 0, most) : 0;
}
