using System.Diagnostics;
using RacingGame.ForceFeedback;
using RacingGame.Session;

namespace RacingGame.Controls;

/// <summary>Runs the feedback processor and deliberate preview on their output's owning worker.</summary>
public sealed class ForceFeedbackRuntime : IDisposable
{
    private static readonly long TestDuration = Stopwatch.Frequency * 800 / 1000;
    private static readonly long TestRamp = Stopwatch.Frequency * 150 / 1000;

    private sealed record Test(ProfileFfb Settings, long Start, long End);
    private sealed record State(ProfileFfb Settings, ForceFeedbackSettings EffectiveSettings, RealtimePhysicsLoop? Loop = null, bool Focused = false,
        bool Editing = false, Test? Test = null);
    private sealed record TestResult(Test Test, string Message);

    private readonly SimulatedForceFeedbackOutput _simulation = new();
    private readonly IForceFeedbackHardware? _hardware;
    private readonly Thread? _simulationWorker;
    private readonly Func<long, bool> _permitRaceSend;
    private readonly SimulationRate _rate;
    private readonly bool _followsBatches;
    private readonly int _ffbHz;
    private readonly int _publicationTimeoutMs;
    private readonly TimeProvider? _testClock;
    private State _state;
    private State? _processing;
    private TestResult? _testResult;
    private IForceFeedbackOutput? _lastOutput;
    private RealtimePhysicsLoop? _processorLoop;
    private IForceFeedbackProcessor? _processor;
    private ForceFeedbackProcessorDescriptor? _processorDescriptor;
    private ForceFeedbackSettings? _processorSettings;
    private string _status = "En attente de la sortie.";
    private volatile bool _stopped;

    public ForceFeedbackRuntime(ProfileFfb settings, nint window, ForceFeedbackHardwareFactory? hardware, bool focused, SimulationRate rate,
        ForceFeedbackRate ffbRate = default, ForceFeedbackProcessorCatalog? processors = null, TimeProvider? testClock = null)
    {
        _testClock = testClock;
        Processors = processors ?? ForceFeedbackProcessorCatalog.CreateDefault();
        _rate = rate;
        _followsBatches = ffbRate.FollowsBatches(rate);
        int ffbHz = _ffbHz = ffbRate.EffectiveFrequencyHz(rate);
        _publicationTimeoutMs = (int)Math.Ceiling(2000d / rate.BatchFrequencyHz);
        _state = new(settings, settings.EffectiveSettings, Focused: focused);
        _permitRaceSend = CanSendRaceForce;
        if (hardware is not null)
        {
            _hardware = hardware(new(window, () => !_stopped && Volatile.Read(ref _state).Focused, MeasuredTick, ffbHz, rate.BatchFrequencyHz,
                _followsBatches ? WaitForPhysics : null));
        }
        else
        {
            _simulationWorker = new Thread(RunWithoutNativeDevice) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = $"Force feedback simulation ({ffbHz} Hz)" };
            _simulationWorker.Start();
        }
    }

    private long _workerAllocatedBytes;

    /// <summary>Managed bytes allocated by the force feedback worker (simulated loop cycles and the hardware callback), cumulative.</summary>
    public long WorkerAllocatedBytes => Volatile.Read(ref _workerAllocatedBytes);

    private void AddWorkerAllocation(long before) =>
        Volatile.Write(ref _workerAllocatedBytes, _workerAllocatedBytes + GC.GetAllocatedBytesForCurrentThread() - before);

    private void MeasuredTick(IForceFeedbackHardware? hardware, long now)
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        Tick(hardware, now);
        AddWorkerAllocation(before);
    }

    public ForceFeedbackProcessorCatalog Processors { get; }
    public IForceFeedbackHardware? Hardware => _hardware;
    public ForceFeedbackHistory History { get; } = new();
    public int EffectiveFrequencyHz => _ffbHz;
    public string Status => Volatile.Read(ref _status);
    public bool IsTestRunning => _state.Test is { } test && Volatile.Read(ref _testResult)?.Test != test;
    public bool DisplaysTestStatus(ProfileFfb settings) => _state.Test?.Settings == settings;
    public bool HasHardware => _hardware is not null;
    public ProfileFfb Settings => _state.Settings;

    public static float GetLimit(ProfileFfb profile) => profile.EffectiveSettings.OutputLimit;

    public void Attach(RealtimePhysicsLoop? loop) => Publish(_state with { Loop = loop, Test = null });
    public void Configure(ProfileFfb settings) => Publish(_state with { Settings = settings, EffectiveSettings = settings.EffectiveSettings, Test = null });
    public void SetFocused(bool focused) => Publish(_state with { Focused = focused, Test = focused ? _state.Test : null });
    public void SetEditing(bool editing) => Publish(_state with { Editing = editing, Test = null });
    public void StopTest() => Publish(_state with { Test = null });

    public string? StartTest(ProfileFfb settings)
    {
        State state = _state;
        if (!state.Editing || !state.Focused) return "Placez l’écran Commandes au premier plan.";
        if (settings.Mode == FfbMode.Disabled) return "Choisissez une sortie simulée ou DirectInput.";
        if (settings.Mode == FfbMode.DirectInput && _hardware is null) return "DirectInput indisponible dans ce mode.";
        if (settings.Mode == FfbMode.DirectInput && settings.Device is null) return "Sélectionnez une sortie FFB.";
        try { settings.Settings.Validate(); }
        catch (ArgumentOutOfRangeException) { return "Un réglage FFB est hors de sa plage autorisée."; }
        if (GetLimit(settings) <= 0) return "Le plafond configuré est à 0 %.";
        long now = TestNow(Stopwatch.GetTimestamp());
        Publish(state with { Test = new(settings, now, now + TestDuration) });
        return null;
    }

    public void Dispose()
    {
        _stopped = true;
        _hardware?.Dispose();
        _simulationWorker?.Join(TimeSpan.FromSeconds(1));
    }

    private void Publish(State state) => Volatile.Write(ref _state, state);

    /// <summary>Temps de la fenêtre de l'essai d'effet : horloge fournie à la construction (vérification), sinon celui de l'appelant.</summary>
    private long TestNow(long now) => _testClock?.GetTimestamp() ?? now;

    private void RunWithoutNativeDevice()
    {
        try
        {
            using CadenceTimer timer = new();
            long interval = Math.Max(1, (long)Math.Round(Stopwatch.Frequency / (double)_ffbHz));
            long deadline = Stopwatch.GetTimestamp();
            while (!_stopped)
            {
                long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
                Tick(null, Stopwatch.GetTimestamp());
                if (_followsBatches && WaitForPhysics())
                {
                    deadline = Stopwatch.GetTimestamp();
                    AddWorkerAllocation(allocatedBefore);
                    continue;
                }
                timer.WaitForNext(ref deadline, interval);
                AddWorkerAllocation(allocatedBefore);
            }
        }
        finally
        {
            _simulation.StopForce();
        }
    }

    /// <summary>Waits for the next physics batch for up to two batch periods, rounded to milliseconds.</summary>
    private bool WaitForPhysics()
    {
        if (Volatile.Read(ref _state).Loop is not { IsRunning: true, IsPaused: false } loop) return false;
        if (!ReferenceEquals(loop, _waitedLoop))
        {
            _waitedLoop = loop;
            _seenBatches = 0;
        }
        if (!loop.WaitForPublication(_seenBatches, _publicationTimeoutMs)) return false;
        _seenBatches = loop.PublishedBatches;
        return true;
    }

    private RealtimePhysicsLoop? _waitedLoop;
    private long _seenBatches;
    private long _sentTick;

    private void Tick(IForceFeedbackHardware? hardware, long now)
    {
        State current = Volatile.Read(ref _state);
        if (current.Editing && current.Test is { } test)
        {
            if (Volatile.Read(ref _testResult) is { } finished && finished.Test == test)
            {
                hardware?.ReleaseOutput();
                Report(finished.Message);
                return;
            }
            long testNow = TestNow(now);
            if (testNow >= test.End)
            {
                FinishTest(hardware, test, "Essai terminé. Force coupée.");
                return;
            }
            Preview(hardware, current, test, now, testNow);
            return;
        }

        if (_processing?.Test is not null)
        {
            _simulation.StopForce();
            hardware?.ReleaseOutput();
        }
        _processing = current;
        ProfileFfb profile = current.Settings;
        ForceFeedbackSettings settings = current.EffectiveSettings;
        bool raceActive = current.Loop is { IsRunning: true, IsPaused: false } && !current.Editing && !_stopped;
        IForceFeedbackOutput output = SelectOutput(hardware, profile, now,
            raceActive && current.Focused && profile.Gain > 0 && settings.OutputLimit > 0);

        if (current.Editing)
        {
            if (_lastOutput is not null) _processor?.Stop(now, _lastOutput);
            Report(!current.Focused ? "Fenêtre hors focus." : profile.Mode switch
            {
                FfbMode.Disabled => "FFB désactivé.",
                FfbMode.Simulated => "Sortie simulée. Prête pour un essai.",
                _ => hardware?.OutputIssue ?? (hardware is null ? "DirectInput indisponible." : "Sortie prête pour un essai.")
            });
            return;
        }

        ForceFeedbackProcessorDescriptor descriptor = Processors.Resolve(profile.Processor);
        if (_processor is null || !ReferenceEquals(_processorDescriptor, descriptor) || _processorSettings != settings || _lastOutput != output || _processorLoop != current.Loop)
        {
            if (_lastOutput is not null) _processor?.Stop(now, _lastOutput);
            _processor = descriptor.Create(settings, profile.Gain, _rate, current.Loop?.SteeringSystem);
            _processorDescriptor = descriptor;
            _processorSettings = settings;
            _processorLoop = current.Loop;
            _lastOutput = output;
        }
        _processor.GlobalGainPercent = profile.Gain;
        long attempt = current.Loop?.RequestedAttempt ?? 0;
        SteeringTorqueSample? sample = null;
        if (current.Loop is { } source)
        {
            bool read = _followsBatches ? source.TryReadSteeringTorque(out var torque) : source.TryReadSteeringTorqueMean(out torque);
            if (read) sample = torque;
        }
        // Le traitement lit le temps sur l'horloge de la boucle servie (Stopwatch en jeu), celle des horodatages de couple ; sans boucle,
        // sur Stopwatch, ou sur l'horloge fournie à la construction (vérification) : les points gardent ainsi une seule base de temps.
        long updateNow = current.Loop is { } clocked ? clocked.Clock.GetTimestamp() : TestNow(Math.Max(now, Stopwatch.GetTimestamp()));
        var point = _processor.Update(sample, attempt, raceActive, updateNow, output, current.Focused, _permitRaceSend);
        History.Publish(point);
        if (sample is { } sent && sent.Tick > _sentTick && point.Status is ForceFeedbackStatus.Active or ForceFeedbackStatus.Simulated)
        {
            _sentTick = sent.Tick;
            if (current.Loop is { } sentLoop)
            {
                long sentAt = sentLoop.Clock.GetTimestamp();
                sentLoop.RecordSendDelay(sentAt - sent.Timestamp);
                sentLoop.Latency.RecordTorqueSent(sent.Attempt, sent.Tick, sentAt);
            }
        }
        Report((profile.Mode == FfbMode.DirectInput ? hardware?.OutputIssue : null) ?? Describe(point.Status));
    }

    private void Preview(IForceFeedbackHardware? hardware, State current, Test test, long now, long testNow)
    {
        if (_processing?.Test != test)
        {
            if (_lastOutput is not null) _processor?.Stop(now, _lastOutput);
            hardware?.ReleaseOutput();
            _processing = current;
        }
        if (_stopped || !current.Focused || Volatile.Read(ref _state) != current)
        {
            FinishTest(hardware, test, "Essai interrompu. Force coupée.");
            return;
        }

        IForceFeedbackOutput output = SelectOutput(hardware, test.Settings, now, acquire: true);
        if (output.Status != ForceFeedbackStatus.Ready)
        {
            FinishTest(hardware, test, hardware?.OutputIssue ?? Describe(output.Status));
            return;
        }

        // Independent of the saved global gain. A new profile can preview at zero with an explicit click.
        float ramp = Math.Clamp(Math.Min(testNow - test.Start, test.End - testNow) / (float)TestRamp, 0f, 1f);
        float force = Math.Min(GetLimit(test.Settings), ProfileFfb.LowForceLimit) * ramp * test.Settings.Settings.Sign;
        if (Volatile.Read(ref _state) != current || !output.TrySend(force))
        {
            FinishTest(hardware, test, hardware?.OutputIssue ?? "Essai interrompu. Force coupée.");
            return;
        }
        Report(output.IsSimulated ? "Essai simulé en cours." : "Essai DirectInput en cours.");
    }

    private void FinishTest(IForceFeedbackHardware? hardware, Test test, string message)
    {
        _simulation.StopForce();
        hardware?.ReleaseOutput();
        Volatile.Write(ref _testResult, new(test, message));
        Report(message);
    }

    private IForceFeedbackOutput SelectOutput(IForceFeedbackHardware? hardware, ProfileFfb profile, long now, bool acquire)
    {
        if (profile.Mode == FfbMode.DirectInput && hardware is not null)
        {
            hardware.SelectOutput(profile.Device, profile.ActuatorCode, now, acquire);
            return hardware;
        }
        hardware?.ReleaseOutput();
        return profile.Mode switch
        {
            FfbMode.Simulated => _simulation,
            FfbMode.DirectInput => UnavailableForceFeedbackOutput.Unsupported,
            _ => UnavailableForceFeedbackOutput.Disabled
        };
    }

    private bool CanSendRaceForce(long attempt)
    {
        State current = Volatile.Read(ref _state);
        return !_stopped && ReferenceEquals(current, _processing) && current.Focused && !current.Editing
            && current.Loop is { IsRunning: true, IsPaused: false } loop && loop.RequestedAttempt == attempt;
    }

    private void Report(string status) => Volatile.Write(ref _status, status);

    public static string Describe(ForceFeedbackStatus status) => status switch
    {
        ForceFeedbackStatus.Disabled => "FFB désactivé",
        ForceFeedbackStatus.Active => "DirectInput actif",
        ForceFeedbackStatus.Simulated => "Sortie simulée",
        ForceFeedbackStatus.DeviceNotFound => "Base non détectée",
        ForceFeedbackStatus.Unsupported => "Actionneur FFB indisponible",
        ForceFeedbackStatus.AcquisitionLost => "Acquisition perdue",
        ForceFeedbackStatus.Unfocused => "Fenêtre hors focus",
        ForceFeedbackStatus.Resetting => "En attente d’un nouvel échantillon",
        ForceFeedbackStatus.Stale => "Flux physique périmé",
        ForceFeedbackStatus.SessionStopped => "Session arrêtée",
        ForceFeedbackStatus.NoTorque => "Couple physique indisponible",
        ForceFeedbackStatus.ZeroGain => "Force globale à 0 %",
        ForceFeedbackStatus.OutputFault => "Échec d’envoi",
        _ => "Sortie prête"
    };
}

public sealed class UnavailableForceFeedbackOutput(ForceFeedbackStatus reason) : IForceFeedbackOutput
{
    public static readonly UnavailableForceFeedbackOutput Disabled = new(ForceFeedbackStatus.Disabled);
    public static readonly UnavailableForceFeedbackOutput Unsupported = new(ForceFeedbackStatus.Unsupported);
    public ForceFeedbackStatus Status => reason;
    public bool TrySend(float normalized) => false;
    public void StopForce() { }
}
