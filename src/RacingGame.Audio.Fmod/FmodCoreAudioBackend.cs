using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.IO;
using RacingGame.Audio;
using RacingGame.Session;

namespace RacingGame.Audio.Fmod;

/// <summary>
/// FMOD 2.04 backend: every synthesized sound (engine, car, contacts, wheel vibration, rain) plays in one Core DSP callback. No recording is
/// played: FMOD is only the way to the sound card, the headphones and the reverb. The callback performs no managed allocations or locks.
/// </summary>
public sealed unsafe partial class FmodCoreAudioBackend : IAudioBackend
{
    private static readonly FMOD.DSP_CREATE_CALLBACK CreateCallback = CreateDsp;
    private static readonly FMOD.DSP_RESET_CALLBACK ResetCallback = ResetDsp;
    private static readonly FMOD.DSP_PROCESS_CALLBACK ProcessCallback = ProcessDsp;
    private static IntPtr s_activeContext;

    private readonly AudioProfile _profile;
    private IntPtr _contextMemory;
    private Context* _context;
    private FMOD.System _system;
    private FMOD.DSP _dsp;
    private FMOD.ChannelGroup _master;
    private FMOD.ChannelGroup _coreGroup;
    private FMOD.DSP _limiterDsp;
    private bool _limiterAttached;
    private FmodMasterReverb? _reverb;
    private FMOD.DSP_DESCRIPTION _description;
    private bool _systemCreated, _systemInitialized, _dspCreated, _attached, _disposed, _paused;
    private AudioVehicleState _vehicle;
    private AudioListener _listener;
    private CabinVibrationSynth? _cabin;
    private GCHandle _cabinHandle;
    private WiperAudioSynth? _wipers;
    private GCHandle _wipersHandle;
    private RainAudioSynth? _rain;
    private GCHandle _rainHandle;
    private float _rainIntensity, _rainView;
    private DrivingAuxSynth? _aux;
    private GCHandle _auxHandle;
    private Vector3[] _wiperSources = [];

    static FmodCoreAudioBackend()
    {
        // Godot can load managed assemblies from its temporary .NET output directory
        // without adding that directory to the Windows native-library search path.
        // Resolve FMOD beside the assembly that contains the linked FMOD bindings.
        NativeLibrary.SetDllImportResolver(typeof(FMOD.System).Assembly, ResolveFmodLibrary);
    }

    public bool IsAvailable => !_disposed && _systemInitialized && _dspCreated;
    public long DroppedEventCount => 0;
    public long ProcessedBlocks => _context == null ? 0 : Interlocked.Read(ref _context->ProcessedBlocks);

    /// <param name="offline">Sans périphérique : chaque <see cref="Update"/> calcule un bloc, sans rien faire entendre (essais).</param>
    public FmodCoreAudioBackend(AudioProfile? profile = null, Action<string>? log = null, bool offline = false)
    {
        _profile = profile ?? new AudioProfile();
        if (FMOD.VERSION.number != 0x00020400)
            throw new NotSupportedException($"Expected FMOD Core 2.04 bindings; found 0x{FMOD.VERSION.number:X8}.");
        if (Interlocked.CompareExchange(ref s_activeContext, new IntPtr(1), IntPtr.Zero) != IntPtr.Zero)
            throw new InvalidOperationException("Only one FMOD Core audio backend may be active.");

        try
        {
            _contextMemory = Marshal.AllocHGlobal(sizeof(Context));
            _context = (Context*)_contextMemory;
            *_context = default;
            _context->SampleRate = 48000;
            Interlocked.Exchange(ref s_activeContext, _contextMemory);

            Check(FMOD.Factory.System_Create(out _system), "System_Create");
            _systemCreated = true;
            Check(_system.getSoftwareFormat(out int sampleRate, out _, out _), "getSoftwareFormat");
            _context->SampleRate = sampleRate is >= 8000 and <= 192000 ? sampleRate : 48000;
            _aux = new DrivingAuxSynth(_profile.DrivingSounds, _context->SampleRate, _profile.IdleRpm);
            _auxHandle = GCHandle.Alloc(_aux);
            _context->AuxHandle = GCHandle.ToIntPtr(_auxHandle);
            if (_profile.CabinVibration is { } cabinSpec)
            {
                _cabin = new CabinVibrationSynth(cabinSpec, _context->SampleRate);
                _cabinHandle = GCHandle.Alloc(_cabin);
                _context->CabinHandle = GCHandle.ToIntPtr(_cabinHandle);
            }
            if (_profile.Wipers is { } wiperSpec)
            {
                _wipers = new WiperAudioSynth(wiperSpec, _context->SampleRate);
                _wipersHandle = GCHandle.Alloc(_wipers);
                _context->WipersHandle = GCHandle.ToIntPtr(_wipersHandle);
            }
            _rain = new RainAudioSynth(_profile.Rain, _context->SampleRate);
            _rainHandle = GCHandle.Alloc(_rain);
            _context->RainHandle = GCHandle.ToIntPtr(_rainHandle);
            if (offline) Check(_system.setOutput(FMOD.OUTPUTTYPE.NOSOUND_NRT), "setOutput");
            CreateListening(log);
            CreateCar(log);
            Check(_system.init(64, FMOD.INITFLAGS._3D_RIGHTHANDED, IntPtr.Zero), "System.Init");
            _systemInitialized = true;
            Check(_system.getMasterChannelGroup(out _master), "getMasterChannelGroup");
            _description = new FMOD.DSP_DESCRIPTION
            {
                pluginsdkversion = FMOD.CONSTANTS.PLUGIN_SDK_VERSION,
                name = new byte[32],
                version = 0x00010000,
                mode = FMOD.DSP_MODE.GENERATOR,
                defaultcooldown = FMOD.CONSTANTS.DSP_COOLDOWN_INFINITE,
                inchannels = 0,
                outchannels = 2,
                create = CreateCallback,
                reset = ResetCallback,
                process = ProcessCallback
            };
            byte[] name = System.Text.Encoding.UTF8.GetBytes("RacingGame Cabin Vibration");
            Array.Copy(name, _description.name, Math.Min(name.Length, _description.name.Length - 1));
            Check(_system.createDSP(ref _description, out _dsp), "createDSP");
            _dspCreated = true;
            // The generator lives in its own child group: a generator at the master tail accepts no input (ERR_DSP_CONNECTION).
            Check(_system.createChannelGroup("RacingGame Core", out _coreGroup), "createChannelGroup");
            Check(_coreGroup.addDSP(FMOD.CHANNELCONTROL_DSP_INDEX.TAIL, _dsp), "ChannelGroup.AddDSP");
            Check(_master.addGroup(_coreGroup), "ChannelGroup.AddGroup");
            // Engine, contacts and wheel vibration can exceed full scale together: a soft limiter on the master avoids hard clipping.
            Check(_system.createDSPByType(FMOD.DSP_TYPE.LIMITER, out _limiterDsp), "createDSP limiter");
            _limiterDsp.setParameterFloat((int)FMOD.DSP_LIMITER.RELEASETIME, 80f);
            _limiterDsp.setParameterFloat((int)FMOD.DSP_LIMITER.CEILING, -1.5f);
            _limiterDsp.setParameterFloat((int)FMOD.DSP_LIMITER.MAXIMIZERGAIN, 0f);
            Check(_master.addDSP(FMOD.CHANNELCONTROL_DSP_INDEX.HEAD, _limiterDsp), "ChannelGroup.AddDSP limiter");
            _limiterAttached = true;
            _reverb = FmodMasterReverb.TryCreate(_system, _master, 1, log);
            _attached = true;
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void SetVehicle(in AudioVehicleState vehicle)
    {
        _vehicle = vehicle;
        _car?.SetVehicle(in vehicle);
    }

    public void SetReverb(in ReverbParams parameters, bool enabled) => _reverb?.Set(in parameters, enabled);

    public void SetListener(in AudioListener listener) => _listener = listener;

    public void SetCabinVibration(CabinVibrationQueue? queue, float viewGain01)
    {
        _engine?.SetInteriorView(viewGain01);
        _car?.SetInteriorView(viewGain01);
        _contacts?.SetInteriorView(viewGain01);
        _aux?.SetInteriorView(viewGain01);
        if (_cabin is not { } cabin) return;
        cabin.Attach(queue);
        cabin.SetViewGain(viewGain01);
    }

    public void SetWipers(WiperAudioQueue? queue, float viewGain01, ReadOnlySpan<Vector3> sourceWorldPositions)
    {
        if (_wipers is not { } wipers) return;
        wipers.Attach(queue);
        wipers.SetViewGain(viewGain01);
        if (_wiperSources.Length != sourceWorldPositions.Length) _wiperSources = new Vector3[sourceWorldPositions.Length];
        sourceWorldPositions.CopyTo(_wiperSources);
    }

    public void SetDrivingSoundGain(float gain)
    {
        _aux?.SetVolume(gain);
        _car?.SetVolume(gain);
    }

    public void SetRain(float intensity01, float viewGain01)
    {
        _rainIntensity = intensity01;
        _rainView = viewGain01;
    }

    /// <summary>Pauses the master group: the generator under it stops and keeps its state.</summary>
    public void SetPaused(bool paused)
    {
        if (!IsAvailable || paused == _paused) return;
        Check(_master.setPaused(paused), "ChannelGroup.SetPaused");
        _paused = paused;
    }

    public void Play(in AudioDiscreteEvent audioEvent)
    {
        if (audioEvent.Kind == AudioEventKind.Backfire) _engine?.Pop(audioEvent.Strength);
        if (audioEvent.Kind == AudioEventKind.GearShift) _car?.Shift(audioEvent.Downshift);
    }

    public void Reset(long attempt)
    {
        _cabin?.Reset(attempt);
        _wipers?.Reset(attempt);
        _rain?.Reset(attempt);
        _aux?.Reset();
        _engine?.Reset();
        _car?.Reset();
        _contacts?.Reset();
        _vehicle = default;
    }

    /// <summary>Updates the place of the sources and the FMOD system once on the client frame.</summary>
    public void Update()
    {
        if (!IsAvailable) return;
        Vector3 forward = NormalizeOr(_listener.Forward, Vector3.UnitX);
        Vector3 up = NormalizeOr(_listener.Up, Vector3.UnitZ);
        Vector3 right = NormalizeOr(Vector3.Cross(forward, up), -Vector3.UnitY);
        _cabin?.SetInteriorBoost(_profile.CabinVibrationGain);
        if (_cabin is { } cabin)
        {
            // Exterior views hear each wheel where it is: pan and distance gain from the listener.
            Span<AudioWheelState> wheels = stackalloc AudioWheelState[4] { _vehicle.FrontLeft, _vehicle.FrontRight, _vehicle.RearLeft, _vehicle.RearRight };
            for (int i = 0; i < wheels.Length; i++)
                cabin.SetWheelSpatial(i, Pan(wheels[i].PositionMeters, _listener.PositionMeters, right),
                    wheels[i].Available ? DistanceGain(wheels[i].PositionMeters, _listener.PositionMeters) : 0f);
        }
        if (_wipers is { } wipers)
        {
            // Every source is heard where it is: pan from the listener, distance gain for the exterior views.
            for (int i = 0; i < _wiperSources.Length; i++)
                wipers.SetSourceSpatial(i, Pan(_wiperSources[i], _listener.PositionMeters, right),
                    _vehicle.FrontLeft.Available ? DistanceGain(_wiperSources[i], _listener.PositionMeters) : 0f);
        }
        _aux?.SetVehicle(in _vehicle);
        if (_rain is { } rain)
        {
            // The rain follows the weather; each wheel throws its spray from where it is (pan and distance gain from the listener).
            rain.SetRain(_rainIntensity, _vehicle.VelocityMps.Length());
            rain.SetViewGain(_rainView);
            Span<AudioWheelState> sprayWheels = stackalloc AudioWheelState[4] { _vehicle.FrontLeft, _vehicle.FrontRight, _vehicle.RearLeft, _vehicle.RearRight };
            for (int i = 0; i < sprayWheels.Length; i++)
                rain.SetWheel(i, sprayWheels[i].Available ? sprayWheels[i].WaterSprayKgPerS : 0f,
                    Pan(sprayWheels[i].PositionMeters, _listener.PositionMeters, right),
                    DistanceGain(sprayWheels[i].PositionMeters, _listener.PositionMeters));
        }
        PlaceCar(right, forward);
        Check(_system.update(), "System.Update");
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _reverb?.Dispose();
        _reverb = null;
        if (_limiterAttached) { _master.removeDSP(_limiterDsp); _limiterDsp.release(); _limiterAttached = false; }
        if (_attached) { _coreGroup.removeDSP(_dsp); _coreGroup.release(); _attached = false; }
        if (_dspCreated) { _dsp.release(); _dspCreated = false; }
        if (_systemCreated)
        {
            if (_systemInitialized) _system.close();
            _system.release();
            _systemInitialized = _systemCreated = false;
        }
        if (_contextMemory != IntPtr.Zero)
        {
            *_context = default;
            Interlocked.CompareExchange(ref s_activeContext, IntPtr.Zero, _contextMemory);
            Marshal.FreeHGlobal(_contextMemory);
            _contextMemory = IntPtr.Zero;
            _context = null;
        }
        else Interlocked.CompareExchange(ref s_activeContext, IntPtr.Zero, new IntPtr(1));
        FreeVoices();
    }

    private static FMOD.RESULT CreateDsp(ref FMOD.DSP_STATE state)
    {
        IntPtr context = Volatile.Read(ref s_activeContext);
        if (context == IntPtr.Zero || context == new IntPtr(1)) return FMOD.RESULT.ERR_INVALID_PARAM;
        state.plugindata = context;
        return FMOD.RESULT.OK;
    }

    private static FMOD.RESULT ResetDsp(ref FMOD.DSP_STATE state)
    {
        Context* c = (Context*)state.plugindata;
        return c is null ? FMOD.RESULT.ERR_INVALID_PARAM : FMOD.RESULT.OK;
    }

    private static FMOD.RESULT ProcessDsp(ref FMOD.DSP_STATE dspState, uint length,
        ref FMOD.DSP_BUFFER input, ref FMOD.DSP_BUFFER output)
    {
        Context* c = (Context*)dspState.plugindata;
        if (c is null || output.buffer == IntPtr.Zero || output.numchannels <= 0 || c->SampleRate <= 0)
            return FMOD.RESULT.ERR_INVALID_PARAM;
        Interlocked.Increment(ref c->ProcessedBlocks);
        float* samples = (float*)output.buffer;
        int channels = output.numchannels;
        // Wheel vibration layer: the handle is an unmanaged slot, the synth itself is allocation free.
        CabinVibrationSynth? cabin = Voice<CabinVibrationSynth>(c->CabinHandle);
        cabin?.BeginBlock((int)length);
        WiperAudioSynth? wipers = Voice<WiperAudioSynth>(c->WipersHandle);
        wipers?.BeginBlock((int)length);
        RainAudioSynth? rain = Voice<RainAudioSynth>(c->RainHandle);
        rain?.BeginBlock();
        DrivingAuxSynth? aux = Voice<DrivingAuxSynth>(c->AuxHandle);
        PipeEngineVoice? engine = Voice<PipeEngineVoice>(c->EngineHandle);
        engine?.BeginBlock((int)length);
        CarSynth? car = Voice<CarSynth>(c->CarHandle);
        ContactVoice? contacts = Voice<ContactVoice>(c->ContactsHandle);
        contacts?.BeginBlock((int)length);
        Crossfeed? crossfeed = Voice<Crossfeed>(c->CrossfeedHandle);

        for (uint frame = 0; frame < length; frame++)
        {
            float left = 0f, right = 0f;
            if (cabin is not null) cabin.NextSample(out left, out right);
            if (wipers is not null)
            {
                wipers.NextSample(out float wiperLeft, out float wiperRight);
                left += wiperLeft; right += wiperRight;
            }
            if (rain is not null)
            {
                rain.NextSample(out float rainLeft, out float rainRight);
                left += rainLeft; right += rainRight;
            }
            if (aux is not null)
            {
                aux.NextSample(out float auxLeft, out float auxRight);
                left += auxLeft; right += auxRight;
            }
            if (crossfeed is not null)
            {
                // Pluie, essuie-glaces, vibrations… : deux voies ordinaires, sorties de la tête. La voiture se place elle-même.
                double wideLeft = left, wideRight = right;
                crossfeed.Process(ref wideLeft, ref wideRight);
                (left, right) = ((float)wideLeft, (float)wideRight);
            }
            if (engine is not null)
            {
                engine.NextSample(out float engineLeft, out float engineRight);
                left += engineLeft; right += engineRight;
            }
            if (car is not null)
            {
                car.NextSample(out float carLeft, out float carRight);
                left += carLeft; right += carRight;
            }
            if (contacts is not null)
            {
                contacts.NextSample(out float contactLeft, out float contactRight);
                left += contactLeft; right += contactRight;
            }
            int offset = (int)frame * channels;
            if (channels == 1) samples[offset] = ClampSample((left + right) * .5f);
            else
            {
                samples[offset] = ClampSample(left);
                samples[offset + 1] = ClampSample(right);
                for (int channel = 2; channel < channels; channel++) samples[offset + channel] = 0f;
            }
        }
        return FMOD.RESULT.OK;
    }

    private static float ClampSample(float value) => float.IsFinite(value) ? Math.Clamp(value, -1f, 1f) : 0f;
}
