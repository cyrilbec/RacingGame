using System.Numerics;
using RacingGame.Audio;

namespace EngineSound.Sim;

public enum View { Cockpit, Around, Flyby, Oval }

/// <summary>Réverbération de Schroeder (peignes amortis et passe-tout) pour un canal.</summary>
internal sealed class Reverb
{
    private readonly float[][] _comb, _all;
    private readonly int[] _combAt, _allAt;
    private readonly double[] _damp;
    private readonly double _feedback, _damping;

    public Reverb(int rate, double[] combMilliseconds, double feedback, double damping)
    {
        _comb = combMilliseconds.Select(ms => new float[(int)(ms * rate / 1000)]).ToArray();
        _all = new[] { 5.0, 1.7 }.Select(ms => new float[(int)(ms * rate / 1000)]).ToArray();
        _combAt = new int[_comb.Length];
        _allAt = new int[_all.Length];
        _damp = new double[_comb.Length];
        _feedback = feedback;
        _damping = damping;
    }

    public double Process(double x)
    {
        double sum = 0;
        for (int i = 0; i < _comb.Length; i++)
        {
            float[] b = _comb[i];
            double y = b[_combAt[i]];
            _damp[i] += (1 - _damping) * (y - _damp[i]);
            b[_combAt[i]] = (float)(x + _feedback * _damp[i]);
            _combAt[i] = (_combAt[i] + 1) % b.Length;
            sum += y;
        }
        sum /= _comb.Length;
        for (int i = 0; i < _all.Length; i++)
        {
            float[] b = _all[i];
            double delayed = b[_allAt[i]], y = delayed - .6 * sum;
            b[_allAt[i]] = (float)(sum + .6 * y);
            _allAt[i] = (_allAt[i] + 1) % b.Length;
            sum = y;
        }
        return sum;
    }
}

/// <summary>Son du moteur à placer : sortie d'échappement et sa demi-différence, compartiment moteur, habitacle et la sienne.</summary>
public readonly record struct EngineVoices(double Exhaust, double Side, double Bay, double Cabin, double CabinSide);

/// <summary>
/// Place la voiture autour de l'auditeur avec le modèle du jeu (<see cref="SpatialModel"/>, <see cref="SpatialSource"/>) :
/// habitacle, tour de la voiture, passage devant un micro ou anneau ; murs, sol, pièce, tunnel, puis limiteur de sortie.
/// Un seul thread.
/// </summary>
public sealed class Listening
{
    private const double PassHalfLength = 130, StraightMeters = 240, TurnRadius = 60, CarLevel = 1.2;
    private const float MicOffset = 7, MicHeight = 1.5f;
    private const int GeometryStep = 32;
    private readonly int _rate;
    private readonly Reverb _roomL, _roomR, _tunnelL, _tunnelR;
    private readonly SpatialSource _exhaust, _bay, _body;
    private readonly SoundPath[] _paths = new SoundPath[SpatialModel.Paths];
    private readonly float[] _groundL = new float[256], _groundR = new float[256];
    private EngineBiquad _groundToneL, _groundToneR;
    private EngineNoise _noise = new(321);
    private int _groundAt, _geometry;
    private double _starter, _position = -PassHalfLength, _envelope, _tunnel, _lap, _cabin;

    public double Room = .15, Volume = .8, Clip = .5;
    /// <summary>Vue « autour » : angle (0 derrière, 180 devant), et distance au centre de la voiture.</summary>
    public double Angle = 20, Radius = 8;
    /// <summary>Murs de part et d'autre de la voiture (m) ; 0 : aucun.</summary>
    public double LeftWall, RightWall;
    public volatile View View = View.Around;
    public volatile bool Tunnel;
    /// <summary>Distance de la voiture au micro, en mètres.</summary>
    public double Distance { get; private set; }

    public Listening(int rate)
    {
        _rate = rate;
        _roomL = new Reverb(rate, [23.1, 29.7, 37.3, 43.9], .72, .45);
        _roomR = new Reverb(rate, [24.7, 31.3, 35.9, 45.1], .72, .45);
        _tunnelL = new Reverb(rate, [61.3, 79.9, 97.1, 113.7], .86, .3);
        _tunnelR = new Reverb(rate, [67.9, 83.3, 101.9, 121.3], .86, .3);
        (_exhaust, _bay, _body) = (new SpatialSource(rate), new SpatialSource(rate, 1), new SpatialSource(rate, 1));
        _groundToneL.LowPass(3000, .6, rate);
        _groundToneR.LowPass(3000, .6, rate);
    }

    /// <summary>Anneau : deux lignes droites et deux virages, micro au bord de la première ; position et sens de la voiture.</summary>
    private (Vector3 Car, Vector3 Forward) Lap(double meters)
    {
        double turn = Math.PI * TurnRadius, lap = 2 * (StraightMeters + turn), half = StraightMeters / 2;
        _lap = (_lap + meters) % lap;
        double s = _lap;
        if (s < StraightMeters) return (At(s - half, 0), Vector3.UnitX);
        if (s < StraightMeters + turn)
        {
            double a = (s - StraightMeters) / TurnRadius;
            return (At(half + TurnRadius * Math.Sin(a), TurnRadius * (1 - Math.Cos(a))), At(Math.Cos(a), Math.Sin(a)));
        }
        if (s < 2 * StraightMeters + turn) return (At(StraightMeters * 1.5 + turn - s, 2 * TurnRadius), -Vector3.UnitX);
        double b = (s - 2 * StraightMeters - turn) / TurnRadius;
        return (At(-half - TurnRadius * Math.Sin(b), TurnRadius * (1 + Math.Cos(b))), At(-Math.Cos(b), -Math.Sin(b)));
    }

    private static Vector3 At(double x, double y) => new((float)x, (float)y, 0);

    /// <summary>Déplace la voiture et recalcule les trajets du son, tous les <see cref="GeometryStep"/> échantillons.</summary>
    private void Place(CarSynthSpec place, double speed)
    {
        double meters = Math.Max(speed, 30) * GeometryStep / _rate;
        Vector3 car = default, forward = Vector3.UnitX, ear = new(0, -MicOffset, MicHeight), right = Vector3.UnitX;
        switch (View)
        {
            case View.Cockpit:
                (ear, right) = (new Vector3(-.1f, .35f, 1), -Vector3.UnitY);
                break;
            case View.Around:
                double a = Angle * Math.PI / 180;
                ear = new Vector3((float)(-Math.Cos(a) * Radius), (float)(Math.Sin(a) * Radius), MicHeight);
                right = Vector3.Normalize(Vector3.Cross(new Vector3(-ear.X, -ear.Y, 0), Vector3.UnitZ));
                break;
            case View.Flyby:
                _position += meters;
                if (_position > PassHalfLength) _position = -PassHalfLength;
                car = At(_position, 0);
                break;
            default:
                (car, forward) = Lap(meters);
                break;
        }
        Vector3 Point(double x, double z) => car + forward * (float)x + Vector3.UnitZ * (float)z;
        bool tunnel = Tunnel;
        float left = (float)(LeftWall > 0 ? LeftWall : tunnel ? 5 : 0), rightWall = (float)(RightWall > 0 ? RightWall : tunnel ? 5 : 0);
        AudioSurroundings walls = new(left, left > 0 ? 1 : 0, rightWall, rightWall > 0 ? 1 : 0, 5, tunnel ? 1 : 0);
        SpatialModel.Fill(_paths, Point(place.ExhaustX, place.ExhaustZ), car, ear, right, forward, in walls, (float)place.Directivity, (float)place.Echo);
        for (int i = 0; i < _paths.Length; i++) _exhaust.Set(i, in _paths[i]);
        _bay.Set(0, SpatialModel.Direct(Point(place.IntakeX, place.IntakeZ), ear, right, forward, 0));
        _body.Set(0, SpatialModel.Direct(Point(place.GearboxX * .5, 0), ear, right, forward, 0));
        Distance = Vector3.Distance(car, ear);
    }

    public void Process(in EngineVoices engine, CarSoundCore body, CarSynthSpec place, double speed, double cranking, out float left, out float right)
    {
        if (--_geometry < 0)
        {
            _geometry = GeometryStep - 1;
            Place(place, speed);
        }
        // Démarreur : un moteur électrique qui peine à chaque compression.
        _starter = (_starter + (170 + 25 * Math.Sin(cranking * 90)) / _rate) % 1;
        double starter = cranking > 0 ? .07 * (_starter * 2 - 1) + .02 * _noise.Next() : 0;

        _cabin += ((View == View.Cockpit ? 1 : 0) - _cabin) * 25.0 / _rate;
        double outside = 1 - _cabin;
        _exhaust.Next(engine.Exhaust, engine.Side, outside, 1 - .7 * _cabin, out double exhaustL, out double exhaustR);
        _bay.Next(engine.Bay + starter, 0, outside, 0, out double bayL, out double bayR);
        _body.Next(body.Outside * CarLevel, 0, outside, 0, out double bodyL, out double bodyR);
        double l = exhaustL + bayL + bodyL, r = exhaustR + bayR + bodyR;

        // Réflexion au sol : arrive un peu après, adoucie.
        (_groundL[_groundAt], _groundR[_groundAt]) = ((float)(l * outside), (float)(r * outside));
        int late = (_groundAt - 110 + _groundL.Length) % _groundL.Length;
        l += .45 * _groundToneL.Process(_groundL[late]);
        r += .45 * _groundToneR.Process(_groundR[late]);
        _groundAt = (_groundAt + 1) % _groundL.Length;

        l += _cabin * (engine.Cabin + engine.CabinSide + body.CabinLeft * CarLevel + starter);
        r += _cabin * (engine.Cabin - engine.CabinSide + body.CabinRight * CarLevel + starter);
        double room = Room * (.4 - .28 * _cabin);
        l += room * _roomL.Process(l);
        r += room * _roomR.Process(r);

        _tunnel += ((Tunnel ? 1 : 0) - _tunnel) * 2.0 / _rate;
        double echoL = _tunnelL.Process(l), echoR = _tunnelR.Process(r), wet = .9 * _tunnel * (1 - .7 * _cabin);
        l += wet * echoL;
        r += wet * echoR;

        // Limiteur : remonte la densité sans saturer brutalement les pointes.
        double peak = Math.Max(Math.Abs(l), Math.Abs(r));
        _envelope = peak > _envelope ? peak : _envelope + (peak - _envelope) * 8.0 / _rate;
        double drive = (.3 + 2.4 * Clip) * Math.Min(1, .75 / Math.Max(_envelope, 1e-6));
        double trim = Volume * Math.Tanh(1.5 * .75) / Math.Tanh((.3 + 2.4 * Clip) * .75);
        left = (float)(Math.Tanh(l * drive) * trim);
        right = (float)(Math.Tanh(r * drive) * trim);
    }
}
