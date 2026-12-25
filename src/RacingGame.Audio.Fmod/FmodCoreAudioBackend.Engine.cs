using System.Numerics;
using System.Runtime.InteropServices;
using RacingGame.Audio;

namespace RacingGame.Audio.Fmod;

/// <summary>
/// Voiture synthétisée (<c>audio.pipeEngine</c> et <c>audio.carSynth</c>) : moteur, boîte, pneus, vent et caisse, joués par le
/// générateur Core. FMOD Studio n'est alors ni démarré ni chargé : aucune banque ne sonne.
/// </summary>
public sealed unsafe partial class FmodCoreAudioBackend
{
    private PipeEngineVoice? _engine;
    private CarSynth? _car;
    private GCHandle _engineHandle, _carHandle;
    private AudioSurroundings _surroundings;

    /// <summary>Vrai si les sons de la voiture sont synthétisés.</summary>
    public bool EngineSynthesized => _engine is not null;

    private void CreateCar(Action<string>? log)
    {
        if (_profile.PipeEngine is not { } pipes) return;
        _engine = new PipeEngineVoice(pipes, _profile, _context->SampleRate);
        _engineHandle = GCHandle.Alloc(_engine);
        _context->EngineHandle = GCHandle.ToIntPtr(_engineHandle);
        _car = new CarSynth(_profile, _context->SampleRate) { Driveline = _engine.DrivelineSound, Gears = !_engine.PlaysGears };
        _carHandle = GCHandle.Alloc(_car);
        _context->CarHandle = GCHandle.ToIntPtr(_carHandle);
        log?.Invoke("Car sounds: synthesized (audio.pipeEngine, driven by the physics), no FMOD bank.");
    }

    public void SetDriveline(RacingGame.Session.DrivelineQueue? queue) => _engine?.Attach(queue);

    public void SetSurroundings(in AudioSurroundings surroundings) => _surroundings = surroundings;

    /// <summary>Place l'échappement, le compartiment moteur et le reste de la voiture autour de l'auditeur.</summary>
    private void PlaceCar(Vector3 right)
    {
        if (_engine is not { } engine) return;
        CarSynthSpec place = _profile.CarSynth;
        Vector3 car = _vehicle.EnginePositionMeters, ear = _listener.PositionMeters;
        Vector3 forward = NormalizeOr(_vehicle.Forward, Vector3.UnitX), up = NormalizeOr(_vehicle.Up, Vector3.UnitZ);
        Vector3 exhaust = car + forward * (float)place.ExhaustX + up * (float)place.ExhaustZ;
        Vector3 intake = car + forward * (float)place.IntakeX + up * (float)place.IntakeZ;
        Span<SoundPath> paths = stackalloc SoundPath[SpatialModel.Paths];
        SpatialModel.Fill(paths, exhaust, car, ear, right, forward, in _surroundings, (float)place.Directivity, (float)place.Echo);
        engine.SetPaths(paths, SpatialModel.Direct(intake, ear, right, forward, 0f));
        _car?.SetPath(SpatialModel.Direct(car + forward * (float)place.GearboxX * .5f, ear, right, forward, 0f));
    }

    private void FreeCar()
    {
        if (_engineHandle.IsAllocated) _engineHandle.Free();
        if (_carHandle.IsAllocated) _carHandle.Free();
    }
}
