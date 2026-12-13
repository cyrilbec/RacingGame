using RacingGame.Host.Features;
using System.Numerics;
using RacingGame.Frontend;

namespace RacingGame.Host;

/// <summary>
/// Émissions, gerbes, herbe écrasée et ornières (plan 68, prompt 07) : transcription de <c>VehicleTireEmissions</c>, des champs
/// <c>GrassDamageField</c> et <c>SoilRutField</c> et de l'émission de <c>SprayView</c> du client Godot. Le publieur convertit les masses
/// cumulées de pneus en nombres de particules par roue (<see cref="EmissionParticleBudget"/>), publie les styles de sol et tient les deux
/// champs au sol, copiés dans <see cref="HostBuffers"/> quand leur révision change. Plan du sol : X et Z du repère moteur de Godot et d'Unity,
/// X et Y de celui d'Unreal, en mètres.
/// </summary>
internal sealed class EffectsPublisher : IHostFeature, IResettableFeature
{
    public string Name => "effects";

    private const double RubberSmokeParticleKg = 0.00015, SteamParticleKg = 0.002, SoilDustParticleKg = 0.002, GrassDustParticleKg = SoilDustParticleKg * 3.0;
    private const float MuddyWetness = 0.35f, RutHalfWidth = 0.16f, GrassHalfWidth = 0.15f, GrassSlipSeconds = 0.25f;
    private const float BowParticleKg = 0.5f, JetParticleKg = 0.3f;
    private const int MaxSprayEmitPerFrame = 64, SprayCars = FrameView.MaxSprayCars;

    /// <summary>Masses (kg) par grain, nappe et motte, taille de motte, profondeur d'ornière (m, 0 = aucune) et masse par brin (0 = aucun).</summary>
    private readonly record struct SoilStyle(double GrainKg, double SheetKg, double ClodKg, float ClodScale, float RutDepth, double ShredKg = 0.0);

    private static SoilStyle StyleOf(HostSurfaceKind surface) => surface switch
    {
        HostSurfaceKind.Sand => new(0.0012, 0.03, 0.12, 1f, 0.035f),
        HostSurfaceKind.Gravel => new(0.006, 0.08, 0.03, 2.4f, 0.02f),
        HostSurfaceKind.Dirt => new(0.0015, 0.04, 0.08, 1.3f, 0.03f),
        HostSurfaceKind.Grass => new(0.008, 0.035, 0.025, 1f, 0f, 0.0012),
        _ => new(0.004, 0.06, 0.06, 1.6f, 0f),
    };

    private static bool IsSoil(HostSurfaceKind surface) =>
        surface is HostSurfaceKind.Sand or HostSurfaceKind.Gravel or HostSurfaceKind.Dirt or HostSurfaceKind.Grass;

    private sealed class Wheel
    {
        public readonly EmissionParticleBudget Smoke = new(), Steam = new(), Dust = new(), Grain = new(), Sheet = new(), Clod = new(), Shred = new();
        public double LastDebrisKg = double.NaN;
        public Vector2 LastContact;
        public bool HasLastContact;
        public float GrassSlip;
    }

    private readonly Wheel[] _wheels = [new(), new(), new(), new()];
    private readonly GrassDamageGrid _grass = new();
    private readonly SoilRutGrid _ruts = new();
    private readonly float[] _bowMass = new float[SprayCars * 4], _jetMass = new float[SprayCars * 4];
    private double _massFactor = 1.0;
    private int _originTileX, _originTileZ;
    private bool _placed;

    /// <summary>Densité des particules en % (réglage <c>ParticleDensity</c>) : masse par particule divisée par <c>pourcent / 100</c> ; 100 = inchangé.</summary>
    public void ConfigureDensity(int percent) => _massFactor = percent > 0 ? 100.0 / percent : 1.0;
    private uint _grassRevision, _rutRevision;
    private bool _grassDirty, _rutDirty;
    private uint _grassCopied, _rutCopied;
    private HostBuffers? _copiedTo;

    /// <summary>Contenu de la fenêtre d'herbe écrasée (RGBA8, <see cref="HostBuffers.GroundFieldTexels"/>²).</summary>
    internal ReadOnlySpan<byte> GrassWindow => _grass.Window;

    /// <summary>Contenu de la fenêtre d'ornières (R8, <see cref="HostBuffers.SoilRutTexels"/>²).</summary>
    internal ReadOnlySpan<byte> RutWindow => _ruts.Window;

    public void Reset()
    {
        foreach (Wheel wheel in _wheels)
        {
            wheel.Smoke.Reset(); wheel.Steam.Reset(); wheel.Dust.Reset(); wheel.Grain.Reset(); wheel.Sheet.Reset(); wheel.Clod.Reset(); wheel.Shred.Reset();
            wheel.LastDebrisKg = double.NaN;
            wheel.HasLastContact = false;
            wheel.GrassSlip = 0f;
        }
        Array.Clear(_bowMass);
        Array.Clear(_jetMass);
        _grass.Clear();
        _ruts.Clear();
        _grassRevision++;
        _rutRevision++;
    }

    /// <summary>Copie les fenêtres dans <paramref name="buffers"/> quand leur révision a changé (au plus une fois par image).</summary>
    internal void CopyTextures(HostBuffers buffers)
    {
        bool fresh = !ReferenceEquals(_copiedTo, buffers);
        _copiedTo = buffers;
        if (fresh || _grassCopied != _grassRevision)
        {
            _grass.Window.CopyTo(buffers.GrassDamageWriteArea);
            _grassCopied = _grassRevision;
        }
        if (fresh || _rutCopied != _rutRevision)
        {
            _ruts.Window.CopyTo(buffers.SoilRutsWriteArea);
            _rutCopied = _rutRevision;
        }
    }

    public void Publish(in FrameContext context, ref FrameView view)
    {
        ref EffectsView fx = ref view.Effects;
        fx = default;
        EngineCoordinates coordinates = context.Coordinates;
        float unit = coordinates.MetersToEngineUnits;
        float dt = context.DeltaSeconds;
        PublishSpray(in view, ref fx, dt);
        if ((view.Tyres.Presence & (1 << 7)) != 0)
        {
            Vector2 center = default;
            for (int w = 0; w < 4; w++) center += Ground(coordinates, view.Wheels[w].Hub.Position) / unit;
            center /= 4f;
            Recentre(center);
            float wetness = view.Weather.Look.OffRoadWetness;
            for (int w = 0; w < 4; w++) EmitWheel(w, in view, ref fx, coordinates, wetness, dt);
            if (_grassDirty) { _grassRevision++; _grassDirty = false; }
            if (_rutDirty) { _rutRevision++; _rutDirty = false; }
        }
        fx.GrassDamageRevision = _grassRevision;
        fx.SoilRutRevision = _rutRevision;
        if (_placed) fx.GroundFieldOriginMeters = new Vector2(_originTileX * GrassDamageGrid.TileMeters, _originTileZ * GrassDamageGrid.TileMeters);
    }

    /// <summary>Plan du sol d'une position ou d'une direction moteur.</summary>
    private static Vector2 Ground(EngineCoordinates coordinates, Vector3 engine) =>
        coordinates.Axes == EngineAxes.Unreal ? new Vector2(engine.X, engine.Y) : new Vector2(engine.X, engine.Z);

    private void Recentre(Vector2 focus)
    {
        int tx = (int)MathF.Floor(focus.X / GrassDamageGrid.TileMeters) - GrassDamageGrid.WindowTiles / 2;
        int tz = (int)MathF.Floor(focus.Y / GrassDamageGrid.TileMeters) - GrassDamageGrid.WindowTiles / 2;
        if (_placed && Math.Abs(tx - _originTileX) < 2 && Math.Abs(tz - _originTileZ) < 2) return;
        _placed = true;
        _originTileX = tx;
        _originTileZ = tz;
        _grass.Place(tx, tz);
        _ruts.Place(tx, tz);
        _grassDirty = _rutDirty = true;
    }

    private void EmitWheel(int index, in FrameView view, ref EffectsView fx, EngineCoordinates coordinates, float wetness, float dt)
    {
        Wheel wheel = _wheels[index];
        ref readonly TireEmissionView emission = ref view.Tyres.Emissions[index];
        HostSurfaceKind surface = (HostSurfaceKind)emission.Surface;
        SoilStyle style = StyleOf(surface);
        bool grassy = surface == HostSurfaceKind.Grass;
        bool muddy = grassy && wetness > MuddyWetness;
        // Les budgets sont lus à chaque image, contact ou non : un compteur n'accumule jamais d'écart caché.
        ref EmissionSpawnView spawn = ref fx.Spawns[index];
        double f = _massFactor;
        spawn.Smoke = (ushort)wheel.Smoke.Take(emission.RubberSmokeKg, RubberSmokeParticleKg * f);
        spawn.Steam = (ushort)wheel.Steam.Take(emission.SteamKg, SteamParticleKg * f);
        spawn.Dust = (ushort)wheel.Dust.Take(emission.SoilDustKg, (!grassy ? SoilDustParticleKg : muddy ? 0.0 : GrassDustParticleKg) * f);
        spawn.Debris = (ushort)wheel.Grain.Take(emission.SoilDebrisKg, style.GrainKg * f, 160);
        spawn.Sheets = (ushort)wheel.Sheet.Take(emission.SoilDebrisKg, (grassy && !muddy ? 0.0 : style.SheetKg) * f, 24);
        spawn.Clods = (ushort)wheel.Clod.Take(emission.SoilDebrisKg, style.ClodKg * f, 24);
        spawn.Grass = (ushort)wheel.Shred.Take(emission.SoilDebrisKg, style.ShredKg * f, 60);
        ref SoilStyleView styleView = ref fx.Styles[index];
        styleView.GrainKg = (float)style.GrainKg;
        styleView.SizeMeters = style.ClodScale;
        styleView.GrassGrainKg = (float)style.ShredKg;

        bool digging = IsSoil(surface) && double.IsFinite(wheel.LastDebrisKg) && emission.SoilDebrisKg > wheel.LastDebrisKg;
        wheel.LastDebrisKg = emission.SoilDebrisKg;
        Vector2 contact = Ground(coordinates, view.Wheels[index].Hub.Position) / coordinates.MetersToEngineUnits;
        if (digging && (style.RutDepth > 0f || grassy))
        {
            Vector2 horizontal = Ground(coordinates, emission.EjectionVelocity);
            float slip = horizontal.Length();
            Vector2 backward = Backward(coordinates, in view.Wheels[index].Hub);
            Vector2 dir = slip > 0.3f ? horizontal / slip : backward.LengthSquared() > 1e-6f ? Vector2.Normalize(backward) : Vector2.Zero;
            Vector2 from = wheel.HasLastContact && Vector2.Distance(wheel.LastContact, contact) < 2f ? wheel.LastContact : contact;
            if (grassy) DamageGrass(wheel, from, contact, backward, slip, wetness, dt);
            else
            {
                _ruts.Stamp(from, contact, -dir, RutHalfWidth, style.RutDepth + 0.025f * Math.Clamp(slip / 10f, 0f, 1f),
                    slip * dt * 0.004f, 1f - Math.Clamp(slip / 3f, 0f, 1f));
                _rutDirty = true;
            }
            wheel.LastContact = contact;
            wheel.HasLastContact = true;
        }
        else if (!IsSoil(surface)) wheel.HasLastContact = false;
    }

    /// <summary>Arrière de la roue dans le plan du sol (le moyeu regarde vers l'avant ISO +X).</summary>
    private static Vector2 Backward(EngineCoordinates coordinates, in EngineTransform hub)
    {
        if (hub.Rotation.LengthSquared() < 1e-12f) return Vector2.Zero;
        return -Ground(coordinates, Vector3.Transform(coordinates.Direction(Vector3.UnitX), hub.Rotation));
    }

    /// <summary>Un passage sur l'herbe : couchée dans le sens du déplacement, arrachée selon la vitesse de glissement lissée.</summary>
    private void DamageGrass(Wheel wheel, Vector2 from, Vector2 contact, Vector2 backward, float slip, float wetness, float dt)
    {
        Vector2 travel = contact - from;
        if (travel.LengthSquared() < 1e-5f) travel = -backward;
        wheel.GrassSlip += (slip - wheel.GrassSlip) * (1f - MathF.Exp(-dt / GrassSlipSeconds));
        slip = wheel.GrassSlip;
        float soft = 1f + 0.5f * wetness;
        float tear = Math.Clamp((slip - 2f) / 6f * soft, 0f, 1f) * 0.85f;
        float dig = Math.Clamp((slip - 1.5f) / 8f * soft, 0f, 1f) * dt * 1.5f;
        _grass.Stamp(from, contact, travel, GrassHalfWidth, 0.92f, tear, dig);
        _grassDirty = true;
    }

    /// <summary>Bouffées d'eau (jet et proue) de chaque roue de chaque voiture, d'après les débits de <see cref="FrameView.SprayCars"/>.</summary>
    private void PublishSpray(in FrameView view, ref EffectsView fx, float dt)
    {
        int cars = Math.Min(1 + view.OpponentCount, SprayCars);
        int total = 0;
        for (int car = 0; car < cars; car++)
        for (int wheel = 0; wheel < 4; wheel++)
        {
            int slot = car * 4 + wheel;
            ref readonly SprayWheelView flow = ref view.SprayCars[car].Wheels[wheel];
            float bowRate = float.IsFinite(flow.BowKgPerS) && flow.BowKgPerS > 0f ? flow.BowKgPerS : 0f;
            float jetRate = float.IsFinite(flow.JetKgPerS) && flow.JetKgPerS > 0f ? flow.JetKgPerS : 0f;
            _bowMass[slot] += bowRate * dt;
            _jetMass[slot] += jetRate * dt;
            int bows = Take(ref _bowMass[slot], BowParticleKg * (float)_massFactor), jets = Take(ref _jetMass[slot], JetParticleKg * (float)_massFactor);
            fx.SprayBowSpawns[slot] = (ushort)bows;
            fx.SprayJetSpawns[slot] = (ushort)jets;
            total += bows + jets;
        }
        for (int slot = cars * 4; slot < _bowMass.Length; slot++) _bowMass[slot] = _jetMass[slot] = 0f;
        fx.SprayPuffSpawn = (ushort)Math.Min(total, ushort.MaxValue);
    }

    private static int Take(ref float accumulated, float particleKg)
    {
        int count = (int)MathF.Floor(accumulated / particleKg);
        if (count <= 0) return 0;
        accumulated -= count * particleKg;
        return Math.Min(count, MaxSprayEmitPerFrame);
    }
}
