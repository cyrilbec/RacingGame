using RacingGame.Session;

namespace RacingGame.Audio;

/// <summary>
/// Moteur à tubes dans le jeu : <see cref="PipeEngine"/> suit la physique pas par pas (<see cref="DrivelineFeed"/>). Dedans, on entend
/// sa prise de son embarquée ; dehors, son échappement et son compartiment moteur sont placés autour de l'auditeur. Les écritures
/// viennent du thread principal, <see cref="BeginBlock"/> et <see cref="NextSample"/> du seul thread de rendu ; sans verrou ni
/// allocation.
/// </summary>
public sealed class PipeEngineVoice
{
    private const double CabinEcho = .3, Loudness = .5;

    private readonly PipeEngine _pipes;
    private readonly DrivelineFeed _feed;
    private readonly SpatialSource _exhaust, _bay;
    private readonly Crossfeed _crossfeed;
    private readonly double _outsideGain, _cabinGain, _viewAlpha, _runAlpha;
    private readonly float[] _left = new float[PipeEngine.BlockSize], _right = new float[PipeEngine.BlockSize];
    private readonly float[] _exhaustOut = new float[PipeEngine.BlockSize], _sideOut = new float[PipeEngine.BlockSize], _bayOut = new float[PipeEngine.BlockSize];
    private int _at = PipeEngine.BlockSize;

    // Producteur (thread principal).
    private int _viewBits, _popBits, _pops, _reset;

    // Thread de rendu.
    private double _view, _level;

    /// <summary><paramref name="spec"/> décrit les conduits et la prise de son ; régimes, couple et rapports viennent de <paramref name="profile"/>.</summary>
    public PipeEngineVoice(PipeEngineSpec spec, AudioProfile profile, int outputRateHz)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(profile);
        PipeEngineSpec fitted = Fit(spec, profile);
        PlaysGears = fitted.GearWhine > 0;
        (_outsideGain, _cabinGain) = Calibrate(fitted, outputRateHz);
        _feed = new DrivelineFeed(outputRateHz);
        _pipes = new PipeEngine(fitted, outputRateHz);
        _pipes.Follow(_feed);
        _pipes.Rephase();
        _exhaust = new SpatialSource(outputRateHz);
        _bay = new SpatialSource(outputRateHz, 1);
        _crossfeed = new Crossfeed(outputRateHz);
        _exhaust.Set(0, new SoundPath(6, 1, 0, 1));
        _bay.Set(0, new SoundPath(6, 1, 0, 1));
        _viewAlpha = 1 - Math.Exp(-1 / (.04 * outputRateHz));
        _runAlpha = 1 - Math.Exp(-1 / (.03 * outputRateHz));
    }

    /// <summary>Boîte de ce moteur, que la voix de la voiture écoute sur le même thread de rendu.</summary>
    public IDrivelineSound DrivelineSound => _feed;

    /// <summary>Vrai si ce moteur joue déjà le chant des pignons.</summary>
    public bool PlaysGears { get; }

    /// <summary>File de la physique ; nulle, le moteur se tait.</summary>
    public void Attach(DrivelineQueue? queue) => _feed.Attach(queue);

    /// <summary>Vue intérieure, de 0 à 1.</summary>
    public void SetInteriorView(float view01) => Write(ref _viewBits, Math.Clamp(Finite(view01), 0f, 1f));

    /// <summary>Trajets du son : <see cref="SpatialModel.Paths"/> pour l'échappement (direct, murs, toit), un pour le compartiment moteur.</summary>
    public void SetPaths(ReadOnlySpan<SoundPath> exhaust, in SoundPath bay)
    {
        for (int i = 0; i < SpatialModel.Paths && i < exhaust.Length; i++) _exhaust.Set(i, in exhaust[i]);
        _bay.Set(0, in bay);
    }

    /// <summary>Écoute au casque : dehors, chaque source autour de la tête ; dedans, la prise stéréo sort de la tête.</summary>
    public bool Headphones { get => _exhaust.Headphones; set => _exhaust.Headphones = _bay.Headphones = value; }

    /// <summary>Retour de flamme publié par la simulation.</summary>
    public void Pop(float strength)
    {
        Write(ref _popBits, Math.Clamp(Finite(strength), 0f, 1f));
        Interlocked.Increment(ref _pops);
    }

    public void Reset()
    {
        _feed.Clear();
        Interlocked.Exchange(ref _pops, 0);
        Volatile.Write(ref _reset, 1);
    }

    /// <summary>Annonce les <paramref name="frames"/> échantillons qui suivent.</summary>
    public void BeginBlock(int frames)
    {
        if (Interlocked.Exchange(ref _reset, 0) == 1)
        {
            _pipes.Rephase();
            _exhaust.Clear();
            _bay.Clear();
            (_at, _level) = (PipeEngine.BlockSize, 0);
        }
        _feed.BeginBlock(frames);
    }

    public void NextSample(out float left, out float right)
    {
        if (_at >= PipeEngine.BlockSize)
        {
            for (int pops = Interlocked.Exchange(ref _pops, 0); pops > 0; pops--) _pipes.Pop(Read(ref _popBits));
            _pipes.Process(_left, _right, _exhaustOut, _sideOut, _bayOut);
            _at = 0;
        }
        _level += ((_feed.Live ? 1 : 0) - _level) * _runAlpha;
        _view += (Read(ref _viewBits) - _view) * _viewAlpha;
        int i = _at++;
        _exhaust.Next(_exhaustOut[i], _sideOut[i], 1 - _view, 1 - (1 - CabinEcho) * _view, out double exhaustLeft, out double exhaustRight);
        _bay.Next(_bayOut[i], 0, 1 - _view, 0, out double bayLeft, out double bayRight);
        double outside = _outsideGain * _level, cabin = _cabinGain * _level * _view;
        double inLeft = _left[i] * cabin, inRight = _right[i] * cabin;
        if (Headphones) _crossfeed.Process(ref inLeft, ref inRight);
        left = (float)Limit((exhaustLeft + bayLeft) * outside + inLeft);
        right = (float)Limit((exhaustRight + bayRight) * outside + inRight);
    }

    /// <summary>Le véhicule fait foi pour ce que la physique connaît ; le vent est joué par la voix de la voiture.</summary>
    public static PipeEngineSpec Fit(PipeEngineSpec spec, AudioProfile profile)
    {
        PipeEngineSpec fitted = PipeEngineSpec.Parse(spec.ToJson());
        (fitted.IdleRpm, fitted.RedlineRpm) = (profile.IdleRpm, profile.RedlineRpm);
        (fitted.Gears, fitted.FinalDrive) = (profile.Gearbox.Forward, profile.Gearbox.Final);
        if (fitted.InputTeeth.Length < fitted.Gears.Length) fitted.InputTeeth = [];
        if (profile.PeakTorqueNm > 0f) fitted.PeakTorqueNm = profile.PeakTorqueNm;
        if (profile.CarSynth.Wind > 0) fitted.Wind = 0;
        fitted.Validate();
        return fitted;
    }

    /// <summary>Le calage vise 0,5 à pleine charge : seuls les à-coups sont arrondis, sous 1.</summary>
    private static double Limit(double x) =>
        Math.Abs(x) <= .7 ? x : Math.CopySign(.7 + .3 * Math.Tanh((Math.Abs(x) - .7) / .3), x);

    private static void Write(ref int slot, float value) => Volatile.Write(ref slot, BitConverter.SingleToInt32Bits(value));
    private static float Read(ref int slot) => BitConverter.Int32BitsToSingle(Volatile.Read(ref slot));
    private static float Finite(float x) => float.IsFinite(x) ? x : 0f;

    /// <summary>Gains des deux vues : même niveau à pleine charge pour toutes les voitures.</summary>
    private static (double Outside, double Cabin) Calibrate(PipeEngineSpec spec, int rate)
    {
        PipeEngine pipes = new(spec, rate);
        pipes.Follow(new SteadyDrive(spec));
        float[] left = new float[PipeEngine.BlockSize], right = new float[left.Length], exhaust = new float[left.Length], side = new float[left.Length], bay = new float[left.Length];
        double outside = 1e-3, cabin = 1e-3;
        for (int block = 0, blocks = rate / 2 / left.Length; block < blocks; block++)
        {
            pipes.Process(left, right, exhaust, side, bay);
            if (block < blocks / 4) continue;
            for (int i = 0; i < left.Length; i++)
            {
                outside = Math.Max(outside, Math.Abs(exhaust[i]) + Math.Abs(side[i]) + .5 * Math.Abs(bay[i]));
                cabin = Math.Max(cabin, Math.Max(Math.Abs(left[i]), Math.Abs(right[i])));
            }
        }
        return (Loudness / outside, Loudness / cabin);
    }

    /// <summary>Pleine charge à 85 % du régime maximal.</summary>
    private sealed class SteadyDrive : PipeDrive
    {
        public SteadyDrive(PipeEngineSpec spec)
        {
            (Rpm, Combustion01, Throttle01, Running) = (spec.RedlineRpm * .85, 1, 1, true);
            BoostBar = spec.Induction == PipeInduction.None ? 0 : spec.Boost;
        }

        public override void Next() { }
    }
}
