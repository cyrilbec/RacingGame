using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.IO;
using RacingGame.Audio;
using RacingGame.Session;

namespace RacingGame.Audio.Fmod;

/// <summary>
/// FMOD 2.04 backend: Studio events for the engine and transients, plus the wheel vibration of the vibrators played by a Core DSP
/// callback (<see cref="CabinVibrationSynth"/>). The callback performs no managed allocations or locks.
/// </summary>
public sealed unsafe class FmodCoreAudioBackend : IAudioBackend
{
    private static readonly FMOD.DSP_CREATE_CALLBACK CreateCallback = CreateDsp;
    private static readonly FMOD.DSP_RESET_CALLBACK ResetCallback = ResetDsp;
    private static readonly FMOD.DSP_PROCESS_CALLBACK ProcessCallback = ProcessDsp;
    private static IntPtr s_activeContext;

    private readonly AudioProfile _profile;
    private IntPtr _contextMemory;
    private Context* _context;
    private FMOD.System _system;
    private FMOD.Studio.System _studio;
    private bool _useStudio;
    private FmodStudioLayer? _studioLayer;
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
    private ImpactSynth? _impacts;
    private FmodImpactSamples? _samples;
    private GCHandle _impactsHandle;
    private ScrapeSynth? _scrape;
    private GCHandle _scrapeHandle;
    private SurfaceAudioSynth? _surface;
    private GCHandle _surfaceHandle;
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

    public FmodCoreAudioBackend(AudioProfile? profile = null, StudioBankSource? studioBank = null, Action<string>? log = null, string? impactSamplesDirectory = null)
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

            if (studioBank is not null) _useStudio = TryCreateStudio(log);
            else log?.Invoke("No FMOD Studio bank for this vehicle: no engine sound, wheel vibrations only.");
            if (!_useStudio) Check(FMOD.Factory.System_Create(out _system), "System_Create");
            _systemCreated = true;
            Check(_system.getSoftwareFormat(out int sampleRate, out _, out _), "getSoftwareFormat");
            _context->SampleRate = sampleRate is >= 8000 and <= 192000 ? sampleRate : 48000;
            _surface = new SurfaceAudioSynth(_context->SampleRate);
            _surfaceHandle = GCHandle.Alloc(_surface);
            _context->SurfaceHandle = GCHandle.ToIntPtr(_surfaceHandle);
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
            _impacts = new ImpactSynth(_context->SampleRate);
            _impactsHandle = GCHandle.Alloc(_impacts);
            _context->ImpactsHandle = GCHandle.ToIntPtr(_impactsHandle);
            _scrape = new ScrapeSynth(_context->SampleRate);
            _scrapeHandle = GCHandle.Alloc(_scrape);
            _context->ScrapeHandle = GCHandle.ToIntPtr(_scrapeHandle);
            if (_useStudio)
            {
                FMOD.RESULT studioInit = _studio.initialize(64, FMOD.Studio.INITFLAGS.ALLOW_MISSING_PLUGINS, FMOD.INITFLAGS._3D_RIGHTHANDED, IntPtr.Zero);
                if (studioInit != FMOD.RESULT.OK)
                {
                    log?.Invoke($"FMOD Studio initialize failed ({studioInit}); no engine sound, wheel vibrations only.");
                    _studio.release();
                    _useStudio = false;
                    Check(FMOD.Factory.System_Create(out _system), "System_Create");
                }
            }
            if (!_useStudio) Check(_system.init(64, FMOD.INITFLAGS._3D_RIGHTHANDED, IntPtr.Zero), "System.Init");
            _systemInitialized = true;
            Check(_system.getMasterChannelGroup(out _master), "getMasterChannelGroup");
            // Master banks build the Studio mixer graph: load them before the Core DSP joins the master group (else ERR_DSP_CONNECTION).
            if (_useStudio) _studioLayer = new FmodStudioLayer(_studio, _profile, studioBank!, log);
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
            // The generator lives in its own child group: a generator at the master tail accepts no input, which blocks Studio event connections (ERR_DSP_CONNECTION).
            Check(_system.createChannelGroup("RacingGame Core", out _coreGroup), "createChannelGroup");
            Check(_coreGroup.addDSP(FMOD.CHANNELCONTROL_DSP_INDEX.TAIL, _dsp), "ChannelGroup.AddDSP");
            Check(_master.addGroup(_coreGroup), "ChannelGroup.AddGroup");
            _samples = FmodImpactSamples.Load(_system, _master, impactSamplesDirectory, log);
            if (_useStudio)
            {
                // Studio engine plus wheel vibration can exceed full scale: a soft limiter on the master avoids hard clipping.
                Check(_system.createDSPByType(FMOD.DSP_TYPE.LIMITER, out _limiterDsp), "createDSP limiter");
                _limiterDsp.setParameterFloat((int)FMOD.DSP_LIMITER.RELEASETIME, 80f);
                _limiterDsp.setParameterFloat((int)FMOD.DSP_LIMITER.CEILING, -1.5f);
                _limiterDsp.setParameterFloat((int)FMOD.DSP_LIMITER.MAXIMIZERGAIN, 0f);
                Check(_master.addDSP(FMOD.CHANNELCONTROL_DSP_INDEX.HEAD, _limiterDsp), "ChannelGroup.AddDSP limiter");
                _limiterAttached = true;
            }
            _reverb = FmodMasterReverb.TryCreate(_system, _master, _useStudio ? 1 : 0, log);
            _attached = true;
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private bool TryCreateStudio(Action<string>? log)
    {
        try
        {
            // fmodstudio.dll depends on fmod.dll, which the OS loader cannot find next to the managed assembly: load Core through P/Invoke first.
            FMOD.Memory.GetStats(out _, out _, false);
            // Godot loads managed assemblies from memory, so the default probing misses fmodstudio.dll: load it by full path.
            System.Runtime.InteropServices.NativeLibrary.Load(System.IO.Path.Combine(AppContext.BaseDirectory, FMOD.Studio.STUDIO_VERSION.dll + ".dll"));
            if (FMOD.Studio.System.create(out _studio) != FMOD.RESULT.OK) return false;
            if (_studio.getCoreSystem(out _system) == FMOD.RESULT.OK) return true;
            _studio.release();
            return false;
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException or FileNotFoundException)
        {
            log?.Invoke($"FMOD Studio library unavailable ({exception.Message}); no engine sound, wheel vibrations only.");
            return false;
        }
    }

    /// <summary>True once the Studio bank is loaded and its events play.</summary>
    public bool StudioActive => _studioLayer is { Ready: true };

    public void SetVehicle(in ConditionedAudioState state, in AudioVehicleState vehicle)
    {
        _vehicle = vehicle;
        _studioLayer?.SetVehicle(in state, in vehicle);
    }

    public void SetReverb(in ReverbParams parameters, bool enabled) => _reverb?.Set(in parameters, enabled);

    public void SetListener(in AudioListener listener)
    {
        _listener = listener;
        _studioLayer?.SetListener(in listener);
    }

    public void SetCabinVibration(CabinVibrationQueue? queue, float viewGain01)
    {
        _studioLayer?.SetView(viewGain01);
        if (_impacts is { } impacts) impacts.Interior01 = viewGain01;
        if (_scrape is { } scrape) scrape.Interior01 = viewGain01;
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

    public void SetRain(float intensity01, float viewGain01)
    {
        _rainIntensity = intensity01;
        _rainView = viewGain01;
    }

    public void SetScrape(in ChassisScrapeState state, ImpactMaterial material, float gain) =>
        _scrape?.SetTarget(state.Active, state.SlideSpeedMps, state.NormalForceNewtons, material, gain);

    /// <summary>Pauses the master group: Studio events and the Core generator under it stop and keep their state.</summary>
    public void SetPaused(bool paused)
    {
        if (!IsAvailable || paused == _paused) return;
        Check(_master.setPaused(paused), "ChannelGroup.SetPaused");
        _paused = paused;
    }

    public void Play(in AudioDiscreteEvent audioEvent)
    {
        if (audioEvent.Kind is AudioEventKind.Impact or AudioEventKind.WheelImpact)
        {
            ImpactTrigger trigger = new(audioEvent.Detail.Cause, audioEvent.Material, audioEvent.Strength, audioEvent.Gain,
                (uint)(audioEvent.Tick * 2654435761L) ^ audioEvent.Detail.Wheel);
            if (audioEvent.Detail.Cause == ImpactCause.Body && (_samples?.Play(in trigger) ?? false)) trigger = trigger with { Gain = trigger.Gain * .5f };
            _impacts?.TryEnqueue(in trigger);
        }
        if (_studioLayer is { Ready: true } layer) layer.Play(in audioEvent);
    }

    public void Reset(long attempt)
    {
        _cabin?.Reset(attempt);
        _wipers?.Reset(attempt);
        _rain?.Reset(attempt);
        _impacts?.Reset();
        _scrape?.Reset();
        _studioLayer?.Reset();
        _vehicle = default;
    }

    /// <summary>Updates the vibration spatialisation, the Studio layer and the FMOD system once on the client frame.</summary>
    public void Update()
    {
        if (!IsAvailable) return;
        _surface?.SetVehicle(in _vehicle);
        Vector3 forward = NormalizeOr(_listener.Forward, Vector3.UnitX);
        Vector3 up = NormalizeOr(_listener.Up, Vector3.UnitZ);
        Vector3 right = NormalizeOr(Vector3.Cross(forward, up), -Vector3.UnitY);
        _cabin?.SetInteriorBoost(StudioActive ? _profile.StudioCabinVibrationGain : 1f);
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
        if (_studioLayer is { } layer) layer.Update(DeltaSeconds());
        Check(_useStudio ? _studio.update() : _system.update(), "System.Update");
    }

    private long _lastUpdateTicks;

    private float DeltaSeconds()
    {
        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        float dt = _lastUpdateTicks == 0 ? 0.016f : (float)((now - _lastUpdateTicks) / (double)System.Diagnostics.Stopwatch.Frequency);
        _lastUpdateTicks = now;
        return Math.Clamp(dt, 0.001f, 0.1f);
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
            if (_useStudio) { _studioLayer?.Dispose(); _studioLayer = null; _studio.release(); }
            else
            {
                if (_systemInitialized) _system.close();
                _system.release();
            }
            _systemInitialized = _systemCreated = false;
        }
        if (_contextMemory != IntPtr.Zero)
        {
            _context->CabinHandle = IntPtr.Zero;
            _context->WipersHandle = IntPtr.Zero;
            _context->RainHandle = IntPtr.Zero;
            _context->SurfaceHandle = IntPtr.Zero;
            _context->ImpactsHandle = IntPtr.Zero;
            _context->ScrapeHandle = IntPtr.Zero;
            Interlocked.CompareExchange(ref s_activeContext, IntPtr.Zero, _contextMemory);
            Marshal.FreeHGlobal(_contextMemory);
            _contextMemory = IntPtr.Zero;
            _context = null;
        }
        else Interlocked.CompareExchange(ref s_activeContext, IntPtr.Zero, new IntPtr(1));
        if (_cabinHandle.IsAllocated) _cabinHandle.Free();
        if (_wipersHandle.IsAllocated) _wipersHandle.Free();
        if (_rainHandle.IsAllocated) _rainHandle.Free();
        if (_surfaceHandle.IsAllocated) _surfaceHandle.Free();
        if (_impactsHandle.IsAllocated) _impactsHandle.Free();
        if (_scrapeHandle.IsAllocated) _scrapeHandle.Free();
    }

    private float DistanceGain(Vector3 source, Vector3 listener)
    {
        Vector3 delta = source - listener;
        float distance = delta.Length();
        if (!float.IsFinite(distance)) return 0f;
        float min = Math.Max(0.1f, FiniteClamp(_profile.MinDistanceMeters, 0.1f, 100f));
        float max = Math.Max(min + 0.1f, FiniteClamp(_profile.MaxDistanceMeters, min + 0.1f, 10000f));
        if (distance >= max) return 0f;
        return distance <= min ? 1f : min / distance * Math.Clamp((max - distance) / (max - min), 0f, 1f);
    }

    private static float Pan(Vector3 source, Vector3 listener, Vector3 right)
    {
        Vector3 direction = source - listener;
        float length = direction.Length();
        return float.IsFinite(length) && length > 1e-4f ? Math.Clamp(Vector3.Dot(direction / length, right), -1f, 1f) : 0f;
    }

    private static Vector3 NormalizeOr(Vector3 value, Vector3 fallback)
    {
        float length = value.Length();
        return float.IsFinite(length) && length > 1e-4f ? value / length : fallback;
    }

    private static float FiniteClamp(float value, float min, float max) =>
        float.IsFinite(value) ? Math.Clamp(value, min, max) : min;

    private static void Check(FMOD.RESULT result, string operation)
    {
        if (result != FMOD.RESULT.OK)
            throw new InvalidOperationException($"FMOD Core {operation} failed: {result}.");
    }

    [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage("SingleFile", "IL3000",
        Justification = "Location vide en NativeAOT (repli sur AppContext.BaseDirectory, deja prevu) ; comportement Godot inchange.")]
    private static IntPtr ResolveFmodLibrary(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
    {
        if (!string.Equals(libraryName, "fmod", StringComparison.OrdinalIgnoreCase)) return IntPtr.Zero;

        string fileName = OperatingSystem.IsWindows() ? "fmod.dll" :
            OperatingSystem.IsMacOS() ? "libfmod.dylib" : "libfmod.so";
        string? assemblyDirectory = string.IsNullOrEmpty(assembly.Location) ? null : Path.GetDirectoryName(assembly.Location);
        string[] candidates =
        [
            assemblyDirectory is null ? string.Empty : Path.Combine(assemblyDirectory, fileName),
            Path.Combine(AppContext.BaseDirectory, fileName),
            Path.Combine(Environment.CurrentDirectory, fileName)
        ];

        foreach (string candidate in candidates)
        {
            if (candidate.Length == 0 || !File.Exists(candidate)) continue;
            try { return NativeLibrary.Load(candidate); }
            catch (DllNotFoundException exception)
            {
                throw new DllNotFoundException($"FMOD Core exists at '{candidate}' but the operating system could not load it or one of its native dependencies.", exception);
            }
            catch (BadImageFormatException exception)
            {
                throw new BadImageFormatException($"FMOD Core at '{candidate}' has an incompatible architecture for this Godot process.", exception);
            }
        }
        return IntPtr.Zero;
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
        CabinVibrationSynth? cabin = c->CabinHandle == IntPtr.Zero ? null
            : System.Runtime.CompilerServices.Unsafe.As<CabinVibrationSynth>(GCHandle.FromIntPtr(c->CabinHandle).Target);
        cabin?.BeginBlock((int)length);
        WiperAudioSynth? wipers = c->WipersHandle == IntPtr.Zero ? null
            : System.Runtime.CompilerServices.Unsafe.As<WiperAudioSynth>(GCHandle.FromIntPtr(c->WipersHandle).Target);
        wipers?.BeginBlock((int)length);
        RainAudioSynth? rain = c->RainHandle == IntPtr.Zero ? null
            : System.Runtime.CompilerServices.Unsafe.As<RainAudioSynth>(GCHandle.FromIntPtr(c->RainHandle).Target);
        rain?.BeginBlock();
        SurfaceAudioSynth? surface = c->SurfaceHandle == IntPtr.Zero ? null
            : System.Runtime.CompilerServices.Unsafe.As<SurfaceAudioSynth>(GCHandle.FromIntPtr(c->SurfaceHandle).Target);
        ImpactSynth? impacts = c->ImpactsHandle == IntPtr.Zero ? null
            : System.Runtime.CompilerServices.Unsafe.As<ImpactSynth>(GCHandle.FromIntPtr(c->ImpactsHandle).Target);
        impacts?.BeginBlock();
        ScrapeSynth? scrape = c->ScrapeHandle == IntPtr.Zero ? null
            : System.Runtime.CompilerServices.Unsafe.As<ScrapeSynth>(GCHandle.FromIntPtr(c->ScrapeHandle).Target);
        scrape?.BeginBlock();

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
            if (impacts is not null)
            {
                impacts.NextSample(out float impactLeft, out float impactRight);
                left += impactLeft; right += impactRight;
            }
            if (scrape is not null)
            {
                scrape.NextSample(out float scrapeLeft, out float scrapeRight);
                left += scrapeLeft; right += scrapeRight;
            }
            if (surface is not null) { float soil = surface.NextSample(); left += soil; right += soil; }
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

    [StructLayout(LayoutKind.Sequential)]
    private struct Context
    {
        public int SampleRate;
        public IntPtr CabinHandle;
        public IntPtr WipersHandle;
        public IntPtr RainHandle;
        public IntPtr SurfaceHandle;
        public IntPtr ImpactsHandle;
        public IntPtr ScrapeHandle;
        public long ProcessedBlocks;
    }
}
