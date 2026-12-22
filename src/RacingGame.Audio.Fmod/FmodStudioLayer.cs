using System.Numerics;
using System.Runtime.InteropServices;
using FMOD.Studio;
using RacingGame.Audio;

namespace RacingGame.Audio.Fmod;

/// <summary>
/// Plays the vehicle FMOD Studio events on the existing Core system. The bank loads without blocking; until it is ready,
/// or if it fails, <see cref="Ready"/> stays false and the vehicle has no engine sound (the wheel vibrations keep playing). Called only from the client frame,
/// never from the physics loop. Parameter ids are resolved once; per-frame calls do not allocate.
/// </summary>
internal sealed class FmodStudioLayer : IDisposable
{
    private sealed class Loop
    {
        public EventInstance Instance;
        public PARAMETER_ID P0, P1;
        public bool Has0, Has1, Started;
    }

    private static readonly int RoleCount = Enum.GetValues<StudioRole>().Length;
    private readonly FMOD.Studio.System _studio;
    private readonly AudioProfile _profile;
    private readonly Action<string>? _log;
    private readonly StudioAudioMapper _mapper;
    private readonly EventDescription[] _descriptions = new EventDescription[RoleCount];
    private readonly bool[] _hasRole = new bool[RoleCount];
    private readonly Loop?[] _skidExt = new Loop?[4], _skidInt = new Loop?[4];
    private readonly List<Loop> _all = new();
    private Loop? _engineExt, _engineInt, _limiter, _transmission, _wind, _turbo, _bodywork, _tractionExt, _tractionInt;
    private readonly Loop?[] _wheels = new Loop?[4];
    private PARAMETER_ID _turboDecay;
    private bool _hasTurboDecay;
    private readonly List<Bank> _banks = new();
    private readonly List<GCHandle> _pins = new();
    private int _engineStoppedFrames;
    private float _interiorTarget;
    private AudioListener _listener;
    private AudioVehicleState _vehicle;
    private ConditionedAudioState _conditioned;
    private bool _hasVehicle;
    private bool _disposed;

    public bool Ready { get; private set; }
    /// <summary>L'événement Studio du turbo est joué par la banque : le sifflement synthétisé se tait.</summary>
    public bool HasTurbo => _turbo is not null;
    public bool Failed { get; private set; }

    public FmodStudioLayer(FMOD.Studio.System studio, AudioProfile profile, StudioBankSource source, Action<string>? log)
    {
        _studio = studio;
        _profile = profile;
        _log = log;
        _mapper = new StudioAudioMapper(profile);
        if (source.Masters is { } masters)
            foreach (StudioBankSource master in masters)
                if (!LoadOne(master, LOAD_BANK_FLAGS.NORMAL)) return;
        LoadOne(source, LOAD_BANK_FLAGS.NONBLOCKING);
    }

    private bool LoadOne(StudioBankSource source, LOAD_BANK_FLAGS flags)
    {
        FMOD.RESULT r;
        Bank bank;
        if (source.FilePath is { } path) r = _studio.loadBankFile(path, flags, out bank);
        else if (source.Bytes is { Length: > 0 } bytes)
        {
            // The pin outlives the non-blocking load and is released once the bank state is final.
            GCHandle pin = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            _pins.Add(pin);
            r = _studio.loadBankMemory(pin.AddrOfPinnedObject(), bytes.Length, flags, out bank);
        }
        else { Fail("no bank data"); return false; }
        if (r != FMOD.RESULT.OK) { Fail($"loadBank {r}"); return false; }
        _banks.Add(bank);
        return true;
    }

    public void SetView(float interior01) => _interiorTarget = interior01;
    public void SetListener(in AudioListener l) => _listener = l;

    public void SetVehicle(in ConditionedAudioState c, in AudioVehicleState v)
    {
        _conditioned = c;
        _vehicle = v;
        _hasVehicle = true;
    }

    public void Reset()
    {
        _mapper.Reset();
        _hasVehicle = false;
        if (Ready) StopAll();
    }

    public void Play(in AudioDiscreteEvent e)
    {
        if (!Ready || !_mapper.TryMap(in e, out StudioOneShot shot) || !_hasRole[(int)shot.Role]) return;
        EventDescription d = _descriptions[(int)shot.Role];
        if (d.createInstance(out EventInstance inst) != FMOD.RESULT.OK) return;
        StudioRole role = shot.Role;
        if (role is StudioRole.BackfireExt or StudioRole.BackfireInt) SetByName(d, inst, _profile.StudioParameters.Throttle, shot.Throttle01);
        else SetByName(d, inst, _profile.StudioParameters.State, shot.State);
        bool interior = role is StudioRole.GearInt or StudioRole.BackfireInt;
        inst.set3DAttributes(Source(interior ? _listener.PositionMeters : _vehicle.EnginePositionMeters,
            interior ? Vector3.Zero : _vehicle.VelocityMps));
        inst.setVolume(MathF.Max(0.1f, e.Strength));
        inst.start();
        inst.release(); // one-shots free themselves when they finish
    }

    public void Update(float dt)
    {
        if (_disposed || Failed) return;
        if (!Ready)
        {
            if (_banks.Count == 0) return;
            bool all = true;
            foreach (Bank bank in _banks)
            {
                bank.getLoadingState(out LOADING_STATE state);
                if (state == LOADING_STATE.ERROR) { Fail($"bank #{_banks.IndexOf(bank)} of {_banks.Count} loading state ERROR"); return; }
                all &= state == LOADING_STATE.LOADED;
            }
            if (!all) return;
            Resolve();
            ReleasePin();
            return;
        }
        if (!_hasVehicle) return;
        _mapper.Update(in _vehicle, in _conditioned, _interiorTarget, dt, out StudioFrame f);
        _studio.setListenerAttributes(0, Attributes(_listener.PositionMeters, _listener.VelocityMps, _listener.Forward, _listener.Up));

        Vector3 engine = _vehicle.EnginePositionMeters, cockpit = _listener.PositionMeters, vel = _vehicle.VelocityMps;
        bool stalled = DriveEngine(_engineExt, f.EngineActive, f.EngineRpmExt, f.EngineThrottle01, f.VolumeExt * f.LimiterChop, engine, vel);
        DriveEngine(_engineInt, f.EngineActive, f.EngineRpmInt, f.EngineThrottle01, f.VolumeInt * f.LimiterChop, cockpit, Vector3.Zero);
        // A loop that keeps stopping while the engine runs means the bank cannot reach the mixer: stop the layer (no engine sound).
        _engineStoppedFrames = stalled ? _engineStoppedFrames + 1 : 0;
        if (_engineStoppedFrames >= 30)
        {
            StopAll();
            Fail("the engine event keeps stopping while the engine runs: a Master bank (audio.studioMasterBanks) is probably missing");
            return;
        }
        if (_transmission is { } t)
        {
            Start(t);
            Set(t.Instance, t.P0, t.Has0, f.TransmissionKmh);
            Set(t.Instance, t.P1, t.Has1, f.TransmissionThrottle01);
            t.Instance.setVolume(f.EngineActive ? 1f : 0f);
            t.Instance.set3DAttributes(Source(engine, vel));
        }
        if (_wind is { } w)
        {
            Start(w);
            Set(w.Instance, w.P0, w.Has0, f.WindKmh);
            w.Instance.set3DAttributes(Source(cockpit, Vector3.Zero));
        }
        if (_limiter is { } lim)
        {
            bool inside = f.Interior01 > 0.5f;
            if (f.Limiter)
            {
                Start(lim);
                Set(lim.Instance, lim.P0, lim.Has0, 0f);
                lim.Instance.set3DAttributes(Source(inside ? cockpit : engine, inside ? Vector3.Zero : vel));
            }
            else if (lim.Started)
            {
                Set(lim.Instance, lim.P0, lim.Has0, 1f);
                lim.Instance.stop(STOP_MODE.ALLOWFADEOUT);
                lim.Started = false;
            }
        }
        Skid(0, f.SkidActive0, f.Skid0, _vehicle.FrontLeft, in f);
        Skid(1, f.SkidActive1, f.Skid1, _vehicle.FrontRight, in f);
        Skid(2, f.SkidActive2, f.Skid2, _vehicle.RearLeft, in f);
        Skid(3, f.SkidActive3, f.Skid3, _vehicle.RearRight, in f);
        Wheel(0, _vehicle.FrontLeft, f.WheelKmh);
        Wheel(1, _vehicle.FrontRight, f.WheelKmh);
        Wheel(2, _vehicle.RearLeft, f.WheelKmh);
        Wheel(3, _vehicle.RearRight, f.WheelKmh);
        bool cabin = f.Interior01 > .5f;
        Vector3 bodyPosition = cabin ? cockpit : engine, bodyVelocity = cabin ? Vector3.Zero : vel;
        if (_turbo is { } turbo)
        {
            Start(turbo);
            Set(turbo.Instance, turbo.P0, turbo.Has0, f.Boost01);
            Set(turbo.Instance, turbo.P1, turbo.Has1, f.BlowOff01);
            Set(turbo.Instance, _turboDecay, _hasTurboDecay, f.BlowOffDecaySeconds);
            turbo.Instance.setVolume(f.EngineActive ? 1f : 0f);
            turbo.Instance.set3DAttributes(Source(bodyPosition, bodyVelocity));
        }
        if (_bodywork is { } body)
        {
            Start(body);
            Set(body.Instance, body.P0, body.Has0, f.Suspension01);
            body.Instance.setVolume(1f);
            body.Instance.set3DAttributes(Source(bodyPosition, bodyVelocity));
        }
        Traction(_tractionExt, f.TractionControl && !cabin, engine, vel);
        Traction(_tractionInt, f.TractionControl && cabin, cockpit, Vector3.Zero);
    }

    private void Wheel(int i, AudioWheelState wheel, float kmh)
    {
        if (_wheels[i] is not { } loop) return;
        Start(loop);
        Set(loop.Instance, loop.P0, loop.Has0, kmh);
        loop.Instance.setVolume(wheel.Available && wheel.HasContact ? 1f : 0f);
        loop.Instance.set3DAttributes(Source(wheel.Available ? wheel.PositionMeters : _vehicle.EnginePositionMeters, _vehicle.VelocityMps));
    }

    /// <summary>The traction-control event sounds at decay 0 and is silent at decay 1.</summary>
    private void Traction(Loop? loop, bool active, Vector3 position, Vector3 velocity)
    {
        if (loop is null) return;
        if (active)
        {
            Start(loop);
            Set(loop.Instance, loop.P0, loop.Has0, 0f);
            loop.Instance.setVolume(1f);
            loop.Instance.set3DAttributes(Source(position, velocity));
        }
        else if (loop.Started)
        {
            Set(loop.Instance, loop.P0, loop.Has0, 1f);
            loop.Instance.stop(STOP_MODE.ALLOWFADEOUT);
            loop.Started = false;
        }
    }

    /// <summary>Starts the engine loop, restarts it if it ended by itself (the bank stops it near 0 rpm) and reports whether it keeps stopping while it should sound.</summary>
    private bool DriveEngine(Loop? loop, bool active, float rpm, float throttle, float volume, Vector3 position, Vector3 velocity)
    {
        if (loop is null) return false;
        bool shouldSound = active && rpm > 500f;
        bool stopped = false;
        if (loop.Started)
        {
            loop.Instance.getPlaybackState(out PLAYBACK_STATE state);
            if (state == PLAYBACK_STATE.STOPPED)
            {
                stopped = shouldSound;
                loop.Started = false;
            }
        }
        if (shouldSound || !loop.Started && active) Start(loop);
        Set(loop.Instance, loop.P0, loop.Has0, rpm);
        Set(loop.Instance, loop.P1, loop.Has1, throttle);
        loop.Instance.setVolume(active ? volume : 0f);
        loop.Instance.set3DAttributes(Source(position, velocity));
        return stopped;
    }

    private void Skid(int i, bool active, float level, AudioWheelState wheel, in StudioFrame f)
    {
        Vector3 pos = wheel.Available ? wheel.PositionMeters : _vehicle.EnginePositionMeters;
        DriveSkid(_skidExt[i], active, level * f.VolumeExt, pos, _vehicle.VelocityMps);
        DriveSkid(_skidInt[i], active, level * f.VolumeInt, _listener.PositionMeters, Vector3.Zero);
    }

    private void DriveSkid(Loop? loop, bool active, float volume, Vector3 position, Vector3 velocity)
    {
        if (loop is null) return;
        if (active)
        {
            Start(loop);
            loop.Instance.setVolume(volume);
            loop.Instance.set3DAttributes(Source(position, velocity));
        }
        else if (loop.Started)
        {
            loop.Instance.stop(STOP_MODE.ALLOWFADEOUT);
            loop.Started = false;
        }
    }

    private static void Start(Loop l)
    {
        if (l.Started) return;
        l.Instance.start();
        l.Started = true;
    }

    private static void Set(EventInstance i, PARAMETER_ID id, bool has, float value)
    {
        if (has) i.setParameterByID(id, value);
    }

    private void Resolve()
    {
        foreach (StudioRole role in Enum.GetValues<StudioRole>())
        {
            string name = role.ToString();
            string key = char.ToLowerInvariant(name[0]) + name[1..];
            if (_profile.StudioEvents is not { } map || !map.TryGetValue(key, out string? id) || string.IsNullOrWhiteSpace(id)) continue;
            FMOD.RESULT r;
            EventDescription d = default;
            if (id.StartsWith('{'))
            {
                r = FMOD.Studio.Util.parseID(id, out FMOD.GUID guid);
                if (r == FMOD.RESULT.OK) r = _studio.getEventByID(guid, out d);
            }
            else r = _studio.getEvent(id, out d);
            if (r != FMOD.RESULT.OK) { _log?.Invoke($"Studio event '{key}' ({id}) not found: {r}."); continue; }
            d.loadSampleData(); // asynchronous: avoids a first-start hitch and a start before samples exist
            _descriptions[(int)role] = d;
            _hasRole[(int)role] = true;
        }
        StudioParameterSet sp = _profile.StudioParameters;
        _engineExt = Make(StudioRole.EngineExt, sp.Rpm, sp.Throttle);
        _engineInt = Make(StudioRole.EngineInt, sp.Rpm, sp.Throttle);
        _transmission = Make(StudioRole.Transmission, sp.DrivetrainSpeed, sp.Throttle);
        _wind = Make(StudioRole.Wind, sp.WindSpeed, null);
        _wind?.Instance.setParameterByName(sp.AirPressure, 1f); // sea-level reference, fixed
        _limiter = Make(StudioRole.Limiter, sp.Decay, null);
        for (int i = 0; i < 4; i++)
        {
            _skidExt[i] = Make(StudioRole.SkidExt, null, null);
            _skidInt[i] = Make(StudioRole.SkidInt, null, null);
        }
        _turbo = Make(StudioRole.Turbo, sp.Boost, sp.BlowOff);
        if (_turbo is not null && _descriptions[(int)StudioRole.Turbo].getParameterDescriptionByName(sp.BlowOffDecay, out PARAMETER_DESCRIPTION decay) == FMOD.RESULT.OK)
        {
            _turboDecay = decay.id;
            _hasTurboDecay = true;
        }
        _bodywork = Make(StudioRole.Bodywork, sp.SuspensionSpeed, null);
        _tractionExt = Make(StudioRole.TractionControlExt, sp.Decay, null);
        _tractionInt = Make(StudioRole.TractionControlInt, sp.Decay, null);
        for (int i = 0; i < 4; i++)
        {
            _wheels[i] = Make(StudioRole.Wheel, sp.WindSpeed, null);
            // Inflation 0 is the sound of a flat tyre; the simulation has no puncture.
            _wheels[i]?.Instance.setParameterByName(sp.Inflation, 1f);
        }
        int roles = _hasRole.Count(h => h);
        Ready = roles > 0;
        if (!Ready) Fail("no configured Studio event resolved");
        else _log?.Invoke($"FMOD Studio bank ready: {roles} event roles.");
    }

    private Loop? Make(StudioRole role, string? p0, string? p1)
    {
        if (!_hasRole[(int)role]) return null;
        EventDescription d = _descriptions[(int)role];
        if (d.createInstance(out EventInstance inst) != FMOD.RESULT.OK) { _log?.Invoke($"Studio {role}: createInstance failed."); return null; }
        Loop l = new() { Instance = inst };
        if (p0 is not null && d.getParameterDescriptionByName(p0, out PARAMETER_DESCRIPTION a) == FMOD.RESULT.OK) { l.P0 = a.id; l.Has0 = true; }
        if (p1 is not null && d.getParameterDescriptionByName(p1, out PARAMETER_DESCRIPTION b) == FMOD.RESULT.OK) { l.P1 = b.id; l.Has1 = true; }
        inst.setVolume(0f);
        _all.Add(l);
        return l;
    }

    private static void SetByName(EventDescription d, EventInstance i, string name, float value)
    {
        if (d.getParameterDescriptionByName(name, out PARAMETER_DESCRIPTION p) == FMOD.RESULT.OK) i.setParameterByID(p.id, value);
    }

    private void StopAll()
    {
        foreach (Loop l in _all)
        {
            l.Instance.stop(STOP_MODE.IMMEDIATE);
            l.Started = false;
        }
    }

    /// <summary>A source turned like the car body: the banks shape their 3D events by the angle to this orientation.</summary>
    private FMOD.ATTRIBUTES_3D Source(Vector3 p, Vector3 v) => _vehicle.Forward == Vector3.Zero
        ? Attributes(p, v, Vector3.UnitX, Vector3.UnitZ)
        : Attributes(p, v, _vehicle.Forward, _vehicle.Up);

    private static FMOD.ATTRIBUTES_3D Attributes(Vector3 p, Vector3 v, Vector3 forward, Vector3 up) => new()
    {
        position = V(p), velocity = V(v), forward = V(forward), up = V(up)
    };

    private static FMOD.VECTOR V(Vector3 x) => new() { x = x.X, y = x.Y, z = x.Z };

    private void Fail(string reason)
    {
        Failed = true;
        Ready = false;
        _log?.Invoke($"FMOD Studio bank unavailable ({reason}); no engine sound, wheel vibrations only.");
        ReleasePin();
    }

    private void ReleasePin()
    {
        foreach (GCHandle pin in _pins) if (pin.IsAllocated) pin.Free();
        _pins.Clear();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Ready = false;
        foreach (Loop l in _all) { l.Instance.stop(STOP_MODE.IMMEDIATE); l.Instance.release(); }
        _all.Clear();
        foreach (Bank bank in _banks) bank.unload();
        _banks.Clear();
        _studio.flushCommands();
        ReleasePin();
    }
}
