using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using RacingGame.Audio;

namespace RacingGame.Audio.Fmod;

/// <summary>
/// Micro par défaut, enregistré par un système FMOD Core à part, sur un thread dédié : <see cref="Start"/> et <see cref="Stop"/>
/// ne font que poster une demande. Le système FMOD n'est créé qu'au premier enregistrement.
/// </summary>
public sealed class FmodVoiceRecorder : IVoiceRecorder
{
    private readonly BlockingCollection<TaskCompletionSource<short[]?>?> _requests = [];
    private readonly Action<string>? _log;
    private Thread? _worker;
    private volatile VoiceRecorderState _state;
    private FMOD.System _system;
    private bool _systemCreated;
    private FMOD.Sound _sound;
    private bool _recording;
    private int _driver, _channels, _rate;
    private uint _position;

    public FmodVoiceRecorder(Action<string>? log = null) => _log = log;

    public VoiceRecorderState State => _state;

    public void Start()
    {
        _state = VoiceRecorderState.Starting;
        if (_worker is null)
        {
            _worker = new Thread(Run) { IsBackground = true, Name = "RacingGame.Voice" };
            _worker.Start();
        }
        _requests.Add(null);
    }

    public Task<short[]?> Stop()
    {
        if (_worker is null || _requests.IsAddingCompleted) return Task.FromResult<short[]?>(null);
        TaskCompletionSource<short[]?> done = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _requests.Add(done);
        return done.Task;
    }

    public void Dispose()
    {
        if (!_requests.IsAddingCompleted) _requests.CompleteAdding();
        _worker?.Join(TimeSpan.FromSeconds(2));
    }

    // Une demande nulle démarre, une demande avec résultat arrête.
    private void Run()
    {
        try
        {
            while (!_requests.IsCompleted)
            {
                // Pendant l'enregistrement : FMOD est mis à jour et la position relevée ; au repos, le thread dort.
                if (!_requests.TryTake(out TaskCompletionSource<short[]?>? request, _recording ? 50 : Timeout.Infinite))
                {
                    if (_recording) Poll();
                    continue;
                }
                if (request is null) Begin();
                else request.TrySetResult(End());
            }
        }
        catch (InvalidOperationException) { } // liste fermée pendant l'attente
        finally
        {
            End();
            if (_systemCreated) _system.release();
        }
    }

    private void Begin()
    {
        try
        {
            End();
            EnsureSystem();
            _driver = SelectDriver(out _rate, out _channels);
            FMOD.CREATESOUNDEXINFO info = new()
            {
                cbsize = Marshal.SizeOf<FMOD.CREATESOUNDEXINFO>(),
                numchannels = _channels,
                defaultfrequency = _rate,
                format = FMOD.SOUND_FORMAT.PCM16,
                length = (uint)(_rate * _channels * sizeof(short) * VoiceAudio.MaxSeconds),
            };
            Check(_system.createSound(IntPtr.Zero, FMOD.MODE.OPENUSER | FMOD.MODE.LOOP_OFF, ref info, out _sound), "createSound");
            _position = 0;
            // Sans boucle : FMOD s'arrête seul au bout de la durée maximale.
            FMOD.RESULT result = _system.recordStart(_driver, _sound, false);
            if (result != FMOD.RESULT.OK)
            {
                _sound.release();
                Check(result, "recordStart");
            }
            _recording = true;
            _state = VoiceRecorderState.Recording;
        }
        catch (Exception exception) when (exception is InvalidOperationException or DllNotFoundException or EntryPointNotFoundException
            or BadImageFormatException or TypeInitializationException)
        {
            _state = VoiceRecorderState.Unavailable;
            _log?.Invoke($"Micro indisponible : {exception.GetBaseException().Message}");
        }
    }

    private void Poll()
    {
        _system.update();
        if (_system.isRecording(_driver, out bool recording) == FMOD.RESULT.OK && recording &&
            _system.getRecordPosition(_driver, out uint position) == FMOD.RESULT.OK)
            _position = position;
        else if (_position > 0)
            _position = (uint)(_rate * VoiceAudio.MaxSeconds); // tampon plein : durée maximale atteinte
    }

    private short[]? End()
    {
        if (!_recording) return null;
        Poll();
        _recording = false;
        _state = VoiceRecorderState.Idle;
        _system.recordStop(_driver);
        try
        {
            uint bytes = Math.Min(_position, (uint)(_rate * VoiceAudio.MaxSeconds)) * (uint)(_channels * sizeof(short));
            if (bytes == 0) return null;
            Check(_sound.@lock(0, bytes, out IntPtr first, out IntPtr second, out uint firstLength, out uint secondLength), "Sound.lock");
            short[] samples = new short[firstLength / sizeof(short)];
            Marshal.Copy(first, samples, 0, samples.Length);
            _sound.unlock(first, second, firstLength, secondLength);
            return VoiceAudio.ToMono16k(samples, _channels, _rate);
        }
        catch (InvalidOperationException exception)
        {
            _log?.Invoke($"Voix non lue : {exception.Message}");
            return null;
        }
        finally { _sound.release(); }
    }

    private void EnsureSystem()
    {
        if (_systemCreated) return;
        // La résolution de fmod.dll est posée une seule fois par le constructeur statique du backend du jeu.
        RuntimeHelpers.RunClassConstructor(typeof(FmodCoreAudioBackend).TypeHandle);
        Check(FMOD.Factory.System_Create(out _system), "System_Create");
        FMOD.RESULT result = _system.init(32, FMOD.INITFLAGS.NORMAL, IntPtr.Zero);
        if (result != FMOD.RESULT.OK)
        {
            _system.release();
            Check(result, "System.init");
        }
        _systemCreated = true;
    }

    /// <summary>Périphérique d'enregistrement par défaut, sinon le premier connecté qui ne reboucle pas la sortie.</summary>
    private int SelectDriver(out int rate, out int channels)
    {
        Check(_system.getRecordNumDrivers(out int count, out _), "getRecordNumDrivers");
        int selected = -1;
        rate = channels = 0;
        for (int i = 0; i < count; i++)
        {
            if (_system.getRecordDriverInfo(i, out string name, 256, out _, out int driverRate, out _, out int driverChannels, out FMOD.DRIVER_STATE state) != FMOD.RESULT.OK ||
                (state & FMOD.DRIVER_STATE.CONNECTED) == 0 || name.Contains("[loopback]", StringComparison.OrdinalIgnoreCase)) continue;
            bool isDefault = (state & FMOD.DRIVER_STATE.DEFAULT) != 0;
            if (selected >= 0 && !isDefault) continue;
            selected = i;
            rate = driverRate;
            channels = driverChannels;
            if (isDefault) break;
        }
        if (selected < 0 || rate is < 8000 or > 192_000 || channels is < 1 or > 8) throw new InvalidOperationException("aucun micro connecté");
        return selected;
    }

    private static void Check(FMOD.RESULT result, string operation)
    {
        if (result != FMOD.RESULT.OK) throw new InvalidOperationException($"FMOD {operation} failed: {result}.");
    }
}
