using RacingGame.Audio;

namespace EngineSound.Sim;

/// <summary>
/// Moteur en volume, construit à partir de la description du véhicule : bancs, angle du V, ordre d'allumage, longueurs
/// d'échappement, silencieux et suralimentation. Les manetons se placent d'eux-mêmes : chaque piston est en haut à son allumage.
/// </summary>
public sealed class EngineModel
{
    private const double Pitch = 1, Bore = .37, Throw = .34, Rod = 1.2, PistonHeight = .4, Deck = 1.98, Head = 2.36, Cover = 2.62;
    private const double ExhaustOpen = 135, ExhaustDuration = 250, IntakeOpen = 355, IntakeDuration = 240;

    private static readonly Color Edge = Color.FromArgb(215, 222, 232), Soft = Color.FromArgb(95, 190, 205, 225), Block = Color.FromArgb(26, 130, 150, 180),
        Metal = Color.FromArgb(128, 138, 152), Dark = Color.FromArgb(52, 58, 68), Pipe = Color.FromArgb(74, 72, 78), Hot = Color.FromArgb(255, 120, 40),
        Cold = Color.FromArgb(60, 130, 200), Charged = Color.FromArgb(120, 90, 150);

    private sealed class Puff { public int Cylinder; public double Progress, Strength; }

    private EngineSynthSpec _spec = new();
    private double[] _angles = [], _charge = [], _last = [], _flash = [];
    private int[] _slot = [];
    private readonly List<Puff> _puffs = [];
    private readonly Random _random = new(1);
    private double _crank, _redline = 8500, _spool, _spin, _length = 3;
    private SimulatorState _state;

    public double CrankDegrees => _crank;
    public double[] FiringAngles => _angles;
    /// <summary>Combien de fois l'image est plus lente que le moteur.</summary>
    public double Slow { get; private set; } = 1;

    public void Load(EngineSynthSpec spec, double redline)
    {
        _spec = spec;
        _redline = redline;
        _angles = spec.FiringAngles();
        int n = _angles.Length;
        (_charge, _last, _flash, _slot) = (new double[n], new double[n], new double[n], new int[n]);
        int[] used = new int[2];
        for (int i = 0; i < n; i++) _slot[i] = used[spec.BankOfCylinder[i] & 1]++;
        _length = Math.Max(used[0], used[1]) * Pitch;
        _puffs.Clear();
    }

    public void SetRedline(double value) => _redline = value;

    private static double Wrap(double a) => (a % 720 + 720) % 720;

    public void Advance(SimulatorState state, double seconds)
    {
        _state = state;
        double turns = state.Rpm > 60 ? .35 + 2.1 * Math.Min(1.1, state.Rpm / _redline) : 0;
        Slow = turns > 0 ? Math.Max(1, state.Rpm / 60 / turns) : 1;
        _crank = Wrap(_crank + turns * 360 * seconds);
        double meters = _spec.HeaderMeters + _spec.CollectorMeters + _spec.ChamberMeters + _spec.TailpipeMeters;
        double travel = Math.Clamp(meters / 500 * Slow * 4, .8, 2.5);
        for (int i = 0; i < _angles.Length; i++)
        {
            double a = Wrap(_crank - _angles[i]);
            if (a < _last[i] - 360)
            {
                _charge[i] = state.Running && !state.Cut ? (.25 + .75 * state.Load) * (.9 + .2 * _random.NextDouble()) : .03;
                _flash[i] = _charge[i];
            }
            if (_last[i] < ExhaustOpen && a >= ExhaustOpen && a - _last[i] < 180 && _puffs.Count < 120)
                _puffs.Add(new Puff { Cylinder = i, Strength = Math.Min(1, _charge[i]) });
            _last[i] = a;
            _flash[i] *= Math.Exp(-seconds / .11);
        }
        foreach (Puff p in _puffs) p.Progress += seconds / travel;
        _puffs.RemoveAll(p => p.Progress >= 1);
        double share = Math.Min(1.2, state.Rpm / _redline), wanted = _spec.Induction == InductionKind.Supercharger ? share : .15 * share + state.Boost / Math.Max(.05, _spec.BoostBar);
        _spool += (wanted - _spool) * Math.Min(1, seconds * 6);
        _spin += _spool * seconds * 22;
    }

    public void Draw(Canvas3D c, Font font)
    {
        int n = _angles.Length;
        if (n == 0) return;
        bool two = _spec.BankOfCylinder.Any(b => b == 1);
        double half = two ? _spec.BankAngleDeg / 2 * Math.PI / 180 : 0, start = -_length / 2;
        c.Target = new V3(.55, two ? .55 * Math.Cos(half) : 1.05, 0);

        // Carter et vilebrequin.
        double sump = .62;
        c.Box(new V3(0, -.78, 0), new V3(_length / 2 + .05, 0, 0), new V3(0, .2, 0), new V3(0, 0, sump), Dark, Edge, -.6);
        for (double x = start - .35; x < _length / 2 + .2; x += .5)
            c.Cylinder(new V3(x, 0, 0), new V3(Math.Min(x + .5, _length / 2 + .3), 0, 0), .11, .11, Metal, Soft);
        Flywheel(c, start - .5);

        V3[][] headers = new V3[n][];
        for (int bank = 0; bank < (two ? 2 : 1); bank++)
        {
            double beta = bank == 0 ? half : -half, side = bank == 0 ? 1 : -1;
            V3 up = new(0, Math.Cos(beta), Math.Sin(beta)), outward = new V3(0, -Math.Sin(beta), Math.Cos(beta)) * side;
            V3 along = new(_length / 2, 0, 0), wide = outward * .5;
            c.Box(up * ((Deck + .55) / 2), along, up * ((Deck - .55) / 2), wide, Block, Soft);
            c.Box(up * ((Deck + Head) / 2), along, up * ((Head - Deck) / 2), wide, Color.FromArgb(46, 120, 135, 160), Soft, .02);
            c.Box(up * ((Head + Cover) / 2), along * .97, up * ((Cover - Head) / 2), wide * .5, Color.FromArgb(58, 96, 112, 140), Edge, .04);

            V3 port = up * ((Deck + Head) / 2) + outward * .5;
            V3 collector = new V3(_length / 2 + .55, port.Y - 1.05, port.Z + side * .45);
            List<(double, double)> down = [];
            for (int i = 0; i < n; i++)
            {
                if ((_spec.BankOfCylinder[i] & 1) != bank) continue;
                double x = start + (_slot[i] + .5) * Pitch + (two ? side * .07 : 0);
                Cylinder(c, i, new V3(x, 0, 0), up, beta, font);
                V3 from = port + new V3(x, 0, 0);
                double reach = .45 + .5 * Math.Clamp(_spec.HeaderMeters, .2, 1.6);
                List<(double, double)> inside = [];
                foreach (Puff p in _puffs)
                    if (p.Cylinder == i) (p.Progress < .5 ? inside : down).Add((p.Progress < .5 ? p.Progress * 2 : p.Progress * 2 - 1, p.Strength));
                c.Tube(Canvas3D.Curve(from, from + outward * reach, collector + new V3(-1.1, .15, side * .1), collector), .105, Pipe, Edge, inside, .25);
                Intake(c, i, up * ((Deck + Head) / 2) - outward * .5 + new V3(x, 0, 0), up, two, outward);
            }
            Tail(c, collector, side, down);
        }
        Plenum(c, two, half);
    }

    private void Cylinder(Canvas3D c, int i, V3 x, V3 up, double beta, Font font)
    {
        double a = Wrap(_crank - _angles[i]), phi = a * Math.PI / 180;
        V3 pin = x + new V3(0, Math.Cos(beta + phi), Math.Sin(beta + phi)) * Throw, opposite = (pin - x) * -1;
        double height = Throw * Math.Cos(phi) + Math.Sqrt(Rod * Rod - Math.Pow(Throw * Math.Sin(phi), 2));
        V3 wrist = x + up * height, web = new(.06, 0, 0);

        // Bielle, maneton, contrepoids.
        foreach (double s in new[] { -.17, .17 })
        {
            V3 m = x + new V3(s, 0, 0);
            c.Box(m + opposite * .15, web * .5, opposite * 1.05, new V3(1, 0, 0).Cross(opposite.Unit()) * .15, Dark, Soft);
        }
        c.Cylinder(pin - new V3(.17, 0, 0), pin + new V3(.17, 0, 0), .09, .09, Metal, Edge);
        c.Cylinder(pin, wrist, .085, .065, Color.FromArgb(150, 160, 174), Edge);

        // Piston, gaz de la chambre, chemise.
        V3 crown = wrist + up * (PistonHeight * .45);
        Color heat = Canvas3D.Mix(Color.FromArgb(158, 168, 182), Hot, .55 * _flash[i]);
        c.Cylinder(wrist - up * (PistonHeight * .55), crown, Bore * .95, Bore * .95, Color.FromArgb(150, 160, 175), Edge, heat);
        bool detail = _angles.Length <= 8;
        if (detail) c.Ring(crown - up * .08, up, Bore * .96, Soft, 1, .05);
        (Color gas, int alpha) = a < 180 ? (Canvas3D.Mix(Color.FromArgb(90, 50, 40), Hot, _charge[i] * (1 - a / 220)), (int)(40 + 120 * _charge[i] * (1 - a / 200)))
            : a < 360 ? (Color.FromArgb(120, 100, 90), 34) : a < 540 ? (Cold, 60) : (Canvas3D.Mix(Cold, Charged, (a - 540) / 180), 80);
        V3 deck = x + up * Deck;
        if (Deck - height - PistonHeight * .45 > .02)
            c.Cylinder(crown, deck, Bore * .93, Bore * .93, Color.FromArgb(alpha, gas), Color.FromArgb(70, 200, 210, 225), Color.FromArgb(alpha / 2, gas), .06);
        c.Ring(deck, up, Bore, Soft, 1.2f, .1);
        if (detail) c.Ring(x + up * .7, up, Bore, Soft, 1, .02);

        // Soupapes : elles descendent dans la chambre en s'ouvrant.
        V3 lateral = up.Cross(new V3(1, 0, 0)) * (beta < 0 ? -1 : 1);
        foreach (var (opens, lasts, sign, tint) in new[] { (IntakeOpen, IntakeDuration, 1.0, Cold), (ExhaustOpen, ExhaustDuration, -1.0, Hot) })
        {
            double phase = Wrap(a - opens), lift = phase < lasts ? Math.Sin(Math.PI * phase / lasts) : 0;
            V3 seat = deck + lateral * (sign * .17) - up * (lift * .13);
            c.Line(seat, seat + up * .5, Soft, 2, .12);
            c.Cylinder(seat - up * .03, seat, .13, .11, lift > .02 ? Canvas3D.Mix(Metal, tint, .7) : Metal, Edge, null, .12);
        }

        // Bobine et éclair d'allumage.
        V3 top = x + up * Cover;
        double flash = Math.Min(1, _flash[i]);
        Color coil = Canvas3D.Mix(Color.FromArgb(70, 78, 90), Color.FromArgb(255, 205, 60), flash * 1.4);
        c.Box(top + up * .07, new V3(.13, 0, 0), up * .07, lateral * .12, coil, Edge, .3);
        if (flash > .03) c.Glow(x + up * (Deck - .05), .5 + .5 * flash, flash * 1.1, .9);
        c.Label(top + up * .34, $"{i + 1}", font, flash > .15 ? Theme.Warm : Theme.Ink, 4);
    }

    private void Flywheel(Canvas3D c, double x)
    {
        V3 a = new(x - .12, 0, 0), b = new(x + .06, 0, 0);
        c.Cylinder(a, b, .86, .86, Dark, Edge, null, -.1);
        double turn = _crank * Math.PI / 180;
        V3 face = c.Faces(new V3(1, 0, 0)) ? b : a;
        for (int k = 0; k < 8; k++)
        {
            var (s, co) = Math.SinCos(turn + k * Math.PI / 4);
            V3 hole = face + new V3(0, co, s) * .56;
            c.Cylinder(hole, hole + new V3(.001, 0, 0), .1, .1, k == 0 ? Hot : Color.FromArgb(20, 22, 28), Soft, k == 0 ? Hot : Color.FromArgb(20, 22, 28), .2);
        }
    }

    private void Intake(Canvas3D c, int i, V3 port, V3 up, bool two, V3 outward)
    {
        double phase = Wrap(_crank - _angles[i] - IntakeOpen), open = phase < IntakeDuration ? Math.Sin(Math.PI * phase / IntakeDuration) : 0;
        V3 end = two ? new V3(port.X, PlenumHeight(_spec.BankAngleDeg / 2 * Math.PI / 180), outward.Z * .12) : new V3(port.X, port.Y + .35, port.Z - .85);
        c.Tube(Canvas3D.Curve(port, port - outward * .3 + up * .1, end - new V3(0, two ? .35 : 0, two ? 0 : -.3), end, 8), .1, Canvas3D.Mix(Dark, Cold, .75 * open), Soft, null, -.05);
    }

    private static double PlenumHeight(double half) => Math.Max(1.35, 2.17 * Math.Cos(half) + .5 * Math.Sin(half) + .55);

    private void Plenum(Canvas3D c, bool two, double half)
    {
        V3 centre = two ? new V3(0, PlenumHeight(half) + .15, 0) : new V3(0, (Deck + Head) / 2 + .35, -1.55), along = new(_length / 2, 0, 0);
        c.Cylinder(centre - along * .95, centre + along * .95, .2, .2, Dark, Edge);
        V3 mouth = centre - along * .95;
        c.Cylinder(mouth - new V3(.32, 0, 0), mouth, .17, .2, Metal, Edge);
        if (_spec.Induction != InductionKind.Supercharger) return;
        V3 blower = centre + new V3(0, .4, 0);
        c.Box(blower, along * .7, new V3(0, .24, 0), new V3(0, 0, .3), Dark, Edge, .1);
        V3 pulley = blower - along * .7;
        c.Cylinder(pulley - new V3(.16, 0, 0), pulley - new V3(.04, 0, 0), .2, .2, Metal, Edge, null, .1);
        Blades(c, pulley - new V3(.17, 0, 0), .18, _spin * 2);
    }

    /// <summary>Collecteur, turbo s'il y en a un, silencieux et sortie d'un banc.</summary>
    private void Tail(Canvas3D c, V3 at, double side, List<(double At, double Strength)> puffs)
    {
        List<(double, double)> first = [.. puffs.Where(p => p.At < .55).Select(p => (p.At / .55, p.Strength))], last = [.. puffs.Where(p => p.At >= .7).Select(p => ((p.At - .7) / .3, p.Strength))];
        c.Cylinder(at - new V3(.12, 0, 0), at + new V3(.2, 0, 0), .2, .15, Pipe, Edge, null, .3);
        if (_spec.Induction == InductionKind.Turbo)
        {
            // Carter de turbine, puis compresseur sur le même arbre.
            V3 turbine = at + new V3(.42, 0, 0);
            c.Cylinder(turbine - new V3(.14, 0, 0), turbine + new V3(.14, 0, 0), .36, .36, Canvas3D.Mix(Pipe, Hot, .35 * Math.Min(1, _spool)), Edge, null, .32);
            V3 wheel = turbine + new V3(.52, 0, 0);
            c.Cylinder(turbine, wheel, .09, .09, Metal, Edge, null, .3);
            c.Cylinder(wheel - new V3(.12, 0, 0), wheel + new V3(.12, 0, 0), .34, .3, Metal, Edge, Color.FromArgb(30, 34, 42), .34);
            Blades(c, wheel + new V3(.13, 0, 0), .26, _spin);
            at = turbine;
        }
        double box = .45 + .5 * Math.Clamp(_spec.ChamberMeters, 0, 1.5), radius = .2 + .14 * _spec.Muffler;
        V3 inlet = at + new V3(.7, -.75, side * .5), outlet = inlet + new V3(box, 0, 0), tip = outlet + new V3(.35 + .22 * _spec.TailpipeMeters, 0, 0);
        c.Tube(Canvas3D.Curve(at + new V3(.05, 0, 0), at + new V3(.3, -.1, side * .25), inlet - new V3(.45, 0, 0), inlet), .13, Pipe, Edge, first, .28);
        c.Cylinder(inlet, outlet, radius, radius, Color.FromArgb(66, 70, 80), Edge, null, .3);
        c.Tube([outlet, (outlet + tip) * .5, tip], .12, Pipe, Edge, last, .29);
        c.Cylinder(tip, tip + new V3(.12, 0, 0), .15, .16, Metal, Edge, Color.FromArgb(18, 18, 22), .33);
        // Clapet : un volet en travers de la sortie, debout quand il est fermé.
        if (_spec.ExhaustValve != ExhaustValveMode.Open)
        {
            double angle = (1 - _state.Valve) * Math.PI / 2;
            V3 flap = new V3(Math.Cos(angle), Math.Sin(angle), 0) * .14, m = tip + new V3(.13, 0, 0);
            c.Box(m, flap, new V3(-flap.Y, flap.X, 0).Unit() * .012, new V3(0, 0, .1), Hot, Edge, .4);
        }
        foreach (var (p, strength) in last)
            if (p > .85) c.Glow(tip + new V3(.3, 0, 0), .35 + .5 * strength, strength * .8, .5);
    }

    private static void Blades(Canvas3D c, V3 centre, double radius, double turn)
    {
        for (int k = 0; k < 7; k++)
        {
            var (s, co) = Math.SinCos(turn + k * 2 * Math.PI / 7);
            var (s2, c2) = Math.SinCos(turn + k * 2 * Math.PI / 7 + .5);
            c.Tube([centre + new V3(0, co, s) * (radius * .2), centre + new V3(0, c2, s2) * radius], .012, Edge, Edge, null, .4);
        }
    }
}
