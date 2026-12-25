using System.Numerics;
using System.Runtime.InteropServices;
using RacingGame.Audio;

namespace RacingGame.Audio.Fmod;

/// <summary>
/// Voiture synthétisée (<c>audio.pipeEngine</c> et <c>audio.carSynth</c>) et contacts calculés : moteur, boîte, freins, vent, caisse,
/// pneus et chocs, joués par le générateur Core.
/// </summary>
public sealed unsafe partial class FmodCoreAudioBackend
{
    private PipeEngineVoice? _engine;
    private CarSynth? _car;
    private ContactVoice? _contacts;
    private GCHandle _engineHandle, _carHandle, _contactsHandle, _crossfeedHandle;
    private AudioSurroundings _surroundings;

    /// <summary>Vrai si l'on écoute au casque : choix de l'utilisateur, ou nom du périphérique.</summary>
    public bool Headphones { get; private set; }

    private void CreateListening(Action<string>? log)
    {
        string device = "";
        if (_system.getDriver(out int driver) == FMOD.RESULT.OK) _system.getDriverInfo(driver, out device, 256, out _, out _, out _, out _);
        Headphones = _profile.Output == SoundOutput.Headphones || (_profile.Output == SoundOutput.Auto && HeadphoneNames.Matches(device));
        log?.Invoke($"Listening: {(Headphones ? "headphones (binaural)" : "speakers")}, device \"{device}\"{(_profile.Output == SoundOutput.Auto ? " (automatic)" : "")}.");
        if (!Headphones) return;
        _crossfeedHandle = GCHandle.Alloc(new Crossfeed(_context->SampleRate));
        _context->CrossfeedHandle = GCHandle.ToIntPtr(_crossfeedHandle);
    }

    private void CreateCar(Action<string>? log)
    {
        if (_profile.Contacts is { } contacts)
        {
            // La vibration de caisse joue déjà les secousses des roues dans l'habitacle.
            _contacts = new ContactVoice(contacts, new ContactSoundSpec(), _context->SampleRate, _profile.CabinVibration is null ? 1 : .35) { Headphones = Headphones };
            _contactsHandle = GCHandle.Alloc(_contacts);
            _context->ContactsHandle = GCHandle.ToIntPtr(_contactsHandle);
        }
        if (_profile.PipeEngine is not { } pipes)
        {
            log?.Invoke("No audio.pipeEngine for this vehicle: no engine sound.");
            return;
        }
        _engine = new PipeEngineVoice(pipes, _profile, _context->SampleRate);
        _engineHandle = GCHandle.Alloc(_engine);
        _context->EngineHandle = GCHandle.ToIntPtr(_engineHandle);
        _car = new CarSynth(_profile, _context->SampleRate) { Driveline = _engine.DrivelineSound, Gears = !_engine.PlaysGears };
        _carHandle = GCHandle.Alloc(_car);
        _context->CarHandle = GCHandle.ToIntPtr(_carHandle);
        _engine.Headphones = _car.Headphones = Headphones;
    }

    public void SetDriveline(RacingGame.Session.DrivelineQueue? queue) => _engine?.Attach(queue);

    public void SetContacts(RacingGame.Session.ContactQueue? queue, IImpactMaterialLookup? materials, in ContactGains gains)
    {
        if (_contacts is not { } contacts) return;
        contacts.Attach(queue);
        contacts.SetMaterials(materials);
        contacts.SetGains(in gains);
    }

    public void SetSurroundings(in AudioSurroundings surroundings) => _surroundings = surroundings;

    /// <summary>Place l'échappement, le compartiment moteur et le reste de la voiture autour de l'auditeur.</summary>
    private void PlaceCar(Vector3 right, Vector3 facing)
    {
        CarSynthSpec place = _profile.CarSynth;
        Vector3 car = _vehicle.EnginePositionMeters, ear = _listener.PositionMeters;
        Vector3 forward = NormalizeOr(_vehicle.Forward, Vector3.UnitX), up = NormalizeOr(_vehicle.Up, Vector3.UnitZ);
        Vector3 exhaust = car + forward * (float)place.ExhaustX + up * (float)place.ExhaustZ;
        Vector3 intake = car + forward * (float)place.IntakeX + up * (float)place.IntakeZ;
        Span<SoundPath> paths = stackalloc SoundPath[SpatialModel.Paths];
        SpatialModel.Fill(paths, exhaust, car, ear, right, forward, in _surroundings, (float)place.Directivity, (float)place.Echo, facing);
        _engine?.SetPaths(paths, SpatialModel.Direct(intake, ear, right, forward, 0f, facing));
        _car?.SetPath(SpatialModel.Direct(car + forward * (float)place.GearboxX * .5f, ear, right, forward, 0f, facing));
        if (_contacts is not { } contacts || _profile.Contacts is not { } shape) return;
        // La physique place la voiture par son centre de masse, les contacts par le milieu des essieux, au sol.
        Vector3 center = shape.CenterOfMass, ground = car - forward * center.X - Vector3.Cross(up, forward) * center.Y - up * center.Z;
        contacts.SetListener(new ContactListener(ground, forward, up, ear, right, facing, _surroundings));
    }

    private void FreeVoices()
    {
        if (_cabinHandle.IsAllocated) _cabinHandle.Free();
        if (_wipersHandle.IsAllocated) _wipersHandle.Free();
        if (_rainHandle.IsAllocated) _rainHandle.Free();
        if (_auxHandle.IsAllocated) _auxHandle.Free();
        if (_engineHandle.IsAllocated) _engineHandle.Free();
        if (_carHandle.IsAllocated) _carHandle.Free();
        if (_contactsHandle.IsAllocated) _contactsHandle.Free();
        if (_crossfeedHandle.IsAllocated) _crossfeedHandle.Free();
    }
}
