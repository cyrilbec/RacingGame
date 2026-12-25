using System.Numerics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Audio;

/// <summary>
/// Carrosserie, structure, obstacle et débris sous les contacts de la physique, en pascals à un mètre. Chaque côté de la caisse est
/// une source à part ; l'obstacle et les débris en forment une autre, au point touché ; la coque, la dernière, au milieu.
/// </summary>
internal sealed class BodyContactSound
{
    public const int Sides = 6, Impact = Sides, Shell = Sides + 1, Sources = Sides + 2;
    private const int Obstacles = 8;
    /// <summary>Vitesse à laquelle un point de contact glisse au plus le long de la caisse (m/s) : plus vite, sa hauteur dériverait.</summary>
    private const float MostGlideMps = 4;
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
    private readonly Vector3[] _points = [new(2, 0, .5f), new(-2, 0, .5f), new(0, .9f, .5f), new(0, -.9f, .5f), new(0, 0, .15f), new(0, 0, 1.2f), new(2, 0, .5f), new(0, 0, .5f)];
    private readonly bool[] _moved = new bool[Sources];
    private readonly int _rate;
    private double _slow;
    private int _untouched;

    public BodyContactSound(int rate, BodyAcoustics body, ContactSoundSpec spec)
    {
        (_body, _spec, _rate, _untouched) = (body, spec, rate, rate);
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
    /// <summary>Place d'une source dans le repère de la voiture : avant, gauche, haut (m).</summary>
    public Vector3 Point(int source) => _points[source];

    /// <summary>Vrai une seule fois quand une source vient d'apparaître à un nouvel endroit.</summary>
    public bool TakeMoved(int source)
    {
        bool moved = _moved[source];
        _moved[source] = false;
        return moved;
    }

    public void Clear()
    {
        foreach (CrushZone zone in _zones) zone.Clear();
        foreach (ModalPanel? obstacle in _obstacles) obstacle?.Clear();
        _shell.Clear();
        _debris.Clear();
        Array.Clear(_moved);
        (_slow, Structure, _untouched) = (0, 0, _rate);
    }

    /// <summary>Un contact d'un pas de la physique, long de <paramref name="samples"/> échantillons.</summary>
    public void Touch(in BodyContactSample c, ImpactMaterial material, int samples, double stepsPerSecond)
    {
        double impulse = Clean(c.NormalImpulseNs, 1e5), closing = Clean(c.ClosingMps, 120), slide = Clean(c.SlideMps, 120);
        if (impulse <= 0) return;
        double energy = .5 * impulse * closing, elastic = _body.ElasticEnergyJ[(int)c.Zone];
        int side = SideOf(c.Zone);
        Place(side, c.LocalPointMeters, !_zones[side].Active, samples);
        // Des débris peuvent encore tinter : l'obstacle ne change d'endroit d'un coup qu'après une demi-seconde sans contact.
        Place(Impact, c.LocalPointMeters, _untouched >= _rate / 2, samples);
        _untouched = 0;
        _zones[side].Touch(energy, closing, impulse * stepsPerSecond, slide, _body.CrushForceN[(int)c.Zone], elastic, material, samples);
        if (energy > elastic) _debris.Throw(energy - elastic);
    }

    private void Place(int source, Vector3 point, bool appears, int samples)
    {
        if (!float.IsFinite(point.X + point.Y + point.Z)) return;
        point = Vector3.Clamp(point, new(-3, -1.2f, .05f), new(3, 1.2f, 1.5f));
        if (appears) (_points[source], _moved[source]) = (point, true);
        else
        {
            Vector3 way = point - _points[source];
            float length = way.Length(), most = MostGlideMps * samples / _rate;
            _points[source] = length <= most ? point : _points[source] + way * (most / length);
        }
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

    /// <summary>Un échantillon de chaque source ; <see cref="Structure"/> donne la part transmise par la coque.</summary>
    public void Step(Span<double> sound)
    {
        double force = 0;
        sound.Clear();
        Array.Clear(_shaking);
        if (_untouched < _rate) _untouched++;
        for (int i = 0; i < Sides; i++)
        {
            CrushZone zone = _zones[i];
            if (!zone.Active) continue;
            sound[i] = zone.Step(_shell.Velocity);
            force += zone.Force;
            _shaking[(int)zone.Material] += zone.Shaking;
        }
        for (int i = 0; i < Obstacles; i++) sound[Impact] += _obstacles[i]!.Step(_shaking[i]);
        sound[Impact] += _spec.Debris * _debris.Step();
        // La coque répond aux variations de la force, pas à son palier.
        _slow += (force - _slow) * _slowAlpha;
        Structure = _spec.Crush * _shell.Step(ShellShare * (force - _slow));
        sound[Shell] = Structure;
    }

    private static double Clean(double x, double most) => double.IsFinite(x) ? Math.Clamp(x, 0, most) : 0;
}
