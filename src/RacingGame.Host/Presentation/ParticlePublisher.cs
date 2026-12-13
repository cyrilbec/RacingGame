using System.Numerics;
using RacingGame.Frontend;
using RacingGame.Host.Features;

namespace RacingGame.Host;

/// <summary>
/// Placement des particules de pneus et de gerbes (plan 81, <c>contrat-placement.md</c>) : calcul en ISO 8855, sortie dans le repère du moteur.
/// Pneus du joueur seulement (les gerbes arrivent au prompt 08). Générateur SplitMix64 en champ, aucune allocation par image.
/// </summary>
internal sealed class ParticlePublisher : IHostFeature, IResettableFeature
{
    private readonly HostBuffers? _buffers;

    /// <param name="buffers">Tampons où déposer les naissances ; absent : seul <see cref="Publish(in FrameView, EngineCoordinates, HostBuffers)"/> est utilisable.</param>
    public ParticlePublisher(HostBuffers? buffers = null) => _buffers = buffers;

    public string Name => "particles";

    public void Publish(in FrameContext context, ref FrameView view) => Publish(in context.Built, context.Coordinates, _buffers!);

    private const float DefaultRadius = 0.33f, Deg2Rad = MathF.PI / 180f;
    private static readonly Vector3 Up = new(0f, 0f, 1f);

    private static readonly ParticleKind[] TyreKinds =
        [ParticleKind.Smoke, ParticleKind.Steam, ParticleKind.Dust, ParticleKind.Grain, ParticleKind.Sheet, ParticleKind.Clod, ParticleKind.Turf, ParticleKind.Shred];

    private float _sprayRangeMeters = 80f;

    /// <summary>Rayon autour de la caméra au-delà duquel une voiture ne projette plus de gerbe (réglage <c>SprayRange</c>).</summary>
    public void ConfigureSprayRange(float meters) => _sprayRangeMeters = meters;
    private readonly Vector3[] _wheelOffset = new Vector3[FrameView.MaxSprayCars * 4];
    private readonly bool[] _hasOffsets = new bool[FrameView.MaxSprayCars];
    private readonly float[] _frontRadius = new float[FrameView.MaxSprayCars], _rearRadius = new float[FrameView.MaxSprayCars];

    private struct SplitMix
    {
        private ulong _state;
        private readonly ulong _seed;
        public SplitMix() { _seed = 1847UL; _state = _seed; }
        public SplitMix(ulong seed) { _seed = seed; _state = seed; }
        public void Reset() => _state = _seed;

        public ulong Next()
        {
            _state += 0x9E3779B97F4A7C15UL;
            ulong z = _state;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        public float U01() => (float)(Next() >> 40) * (1f / 16777216f);
        public float U(float a, float b) => a + U01() * (b - a);
        public float J() => U(-1f, 1f);

        public float G()
        {
            float u = 1f - U01(), v = U01();
            return MathF.Sqrt(-2f * MathF.Log(u)) * MathF.Cos(MathF.Tau * v);
        }
    }

    private SplitMix _rng = new();
    /// <summary>Tirages des débris de bord de piste, séparés de <see cref="_rng"/> : sans objet, la suite des autres particules est inchangée.</summary>
    private SplitMix _debrisRng = new(DebrisSeed);
    private const ulong DebrisSeed = 0x5EEDD0B5UL;
    private const byte NoFlags = 0xFF;
    private const int BreakDebris = 16, WakeDebris = 4;
    private byte[] _previousFlags = [];
    private int _count, _dropped;

    /// <summary>Dimensionne une fois le suivi des drapeaux des objets de bord de piste (un par entrée de <c>SessionInfo.TracksideObjects</c>).</summary>
    public void ConfigureTrackside(int count)
    {
        _previousFlags = new byte[Math.Max(count, 0)];
        Array.Fill(_previousFlags, NoFlags);
    }

    /// <summary>Rayons des roues 0-1 et 2-3 de la voiture <paramref name="car"/> (0 = joueur) ; non configurée : 0,33 m.</summary>
    public void Configure(int car, float frontRadiusMeters, float rearRadiusMeters)
    {
        if ((uint)car >= (uint)_frontRadius.Length) return;
        _frontRadius[car] = frontRadiusMeters;
        _rearRadius[car] = rearRadiusMeters;
    }

    /// <summary>Générateurs remis à leur graine, drapeaux de bord de piste oubliés, tampon vidé.</summary>
    public void Reset()
    {
        _rng.Reset();
        _debrisRng.Reset();
        Array.Fill(_previousFlags, NoFlags);
        _count = 0;
        _dropped = 0;
    }

    /// <summary>Remplace le contenu de <c>buffers.ParticleSpawns</c> et <c>ParticleSpawnsDropped</c>, après <see cref="EffectsPublisher"/> sur la même vue.</summary>
    public void Publish(in FrameView view, EngineCoordinates coordinates, HostBuffers buffers)
    {
        _count = 0;
        _dropped = 0;
        Span<ParticleSpawnView> area = buffers.ParticleWriteArea;
        if ((view.Tyres.Presence & (1 << 7)) != 0)
            for (int w = 0; w < 4; w++) EmitWheel(w, in view, coordinates, area);
        if (view.Effects.SprayPuffSpawn > 0) EmitSpray(in view, coordinates, area);
        EmitDebris(buffers.TracksideObjects, coordinates, area);
        buffers.CommitParticles(_count, _dropped);
    }

    /// <summary>Débris des objets mobiles : 16 à la casse (bit 2 de 0 à 1), 4 au réveil par un choc (bit 1 de 1 à 0).</summary>
    private void EmitDebris(ReadOnlySpan<TracksideObjectView> objects, EngineCoordinates coordinates, Span<ParticleSpawnView> area)
    {
        for (int i = 0; i < objects.Length; i++)
        {
            ref readonly TracksideObjectView o = ref objects[i];
            if (o.Family != 2 || (uint)i >= (uint)_previousFlags.Length) continue;
            byte before = _previousFlags[i], now = o.Flags;
            _previousFlags[i] = now;
            if (before == NoFlags) continue;
            int n = (before & 4) == 0 && (now & 4) != 0 ? BreakDebris : (before & 2) != 0 && (now & 2) == 0 ? WakeDebris : 0;
            if (n == 0) continue;
            Vector3 origin = coordinates.ToIsoPosition(o.Pose.Position);
            for (int k = 0; k < n; k++)
            {
                if (_count >= area.Length) { _dropped++; continue; }
                Vector3 p = origin + new Vector3(_debrisRng.U(-.3f, .3f), _debrisRng.U(-.3f, .3f), _debrisRng.U(-.3f, .3f));
                Vector3 v = new(_debrisRng.U(-2f, 2f), _debrisRng.U(-2f, 2f), _debrisRng.U(1f, 3f));
                area[_count++] = new ParticleSpawnView
                {
                    Position = coordinates.Position(p),
                    Velocity = coordinates.Direction(v) * coordinates.MetersToEngineUnits,
                    Scale = 1f,
                    Seed = (uint)_debrisRng.Next(),
                    Kind = (byte)ParticleKind.Debris, Car = 255,
                };
            }
        }
    }

    /// <summary>Centres de roue d'une voiture dans le repère de sa caisse (ISO, mètres), pour les adversaires dont la vue ne porte que la caisse.</summary>
    public void ConfigureWheelOffsets(int car, ReadOnlySpan<Vector3> isoOffsets)
    {
        if ((uint)car >= (uint)FrameView.MaxSprayCars || isoOffsets.Length < 4) return;
        for (int w = 0; w < 4; w++) _wheelOffset[car * 4 + w] = isoOffsets[w];
        _hasOffsets[car] = true;
    }

    private void EmitSpray(in FrameView view, EngineCoordinates coordinates, Span<ParticleSpawnView> area)
    {
        float unit = coordinates.MetersToEngineUnits;
        Vector3 camera = coordinates.ToIsoPosition(view.Camera.Pose.Position);
        int cars = Math.Min(1 + view.OpponentCount, FrameView.MaxSprayCars);
        for (int c = 0; c < cars; c++)
        {
            ref readonly EngineTransform bodyPose = ref (c == 0 ? ref view.Body : ref view.Opponents[c - 1].Body);
            Vector3 centre = coordinates.ToIsoPosition(bodyPose.Position);
            if (!(Vector3.DistanceSquared(centre, camera) <= _sprayRangeMeters * _sprayRangeMeters)) continue;
            Quaternion rotation = bodyPose.Rotation.LengthSquared() >= 1e-12f ? coordinates.ToIsoRotation(bodyPose.Rotation) : Quaternion.Identity;
            Vector3 forward = Vector3.Transform(Vector3.UnitX, rotation), up = Vector3.Transform(Vector3.UnitZ, rotation);
            Vector3 right = -Vector3.Transform(Vector3.UnitY, rotation);
            Vector3 vel = coordinates.ToIsoPosition(view.SprayCars[c].Velocity * unit);
            if (!float.IsFinite(vel.X) || !float.IsFinite(vel.Y) || !float.IsFinite(vel.Z)) vel = default;
            float speed = vel.Length();
            for (int w = 0; w < 4; w++)
            {
                int slot = 4 * c + w;
                int bows = view.Effects.SprayBowSpawns[slot], jets = view.Effects.SprayJetSpawns[slot];
                if (bows + jets == 0) continue;
                float r = (w < 2 ? _frontRadius[c] : _rearRadius[c]);
                if (!(r > 0f)) r = DefaultRadius;
                Vector3 wheelCentre = c == 0 ? coordinates.ToIsoPosition(view.Wheels[w].Hub.Position)
                    : centre + Vector3.Transform(_hasOffsets[c] ? _wheelOffset[slot] : new Vector3(0f, 0f, r), rotation);
                Vector3 contact = wheelCentre - up * r;
                Vector3 side = (w & 1) == 0 ? -right : right;
                Vector3 bowOrigin = contact + forward * (0.9f * r) + side * 0.15f;
                Vector3 bowBase = vel * 0.3f + side * (2f + 0.15f * speed) + up * (1f + 0.05f * speed);
                for (int i = 0; i < bows; i++) EmitSprayParticle(ParticleKind.SprayBow, c, w, bowOrigin, bowBase, coordinates, area);
                Vector3 jetOrigin = contact - forward * (0.4f * r) + up * (0.6f * r);
                Vector3 jetBase = vel * 0.85f + up * (0.08f * speed);
                for (int i = 0; i < jets; i++) EmitSprayParticle(ParticleKind.SprayJet, c, w, jetOrigin, jetBase, coordinates, area);
            }
        }
    }

    private void EmitSprayParticle(ParticleKind kind, int car, int wheel, Vector3 origin, Vector3 baseVelocity, EngineCoordinates coordinates, Span<ParticleSpawnView> area)
    {
        if (_count >= area.Length) { _dropped++; return; }
        float k = 1f + 0.15f * _rng.J();
        Vector3 v = baseVelocity * k + new Vector3(0.5f * _rng.J(), 0.5f * _rng.J(), 0.5f * _rng.J()) * (0.15f * baseVelocity.Length());
        area[_count++] = new ParticleSpawnView
        {
            Position = coordinates.Position(origin),
            Velocity = coordinates.Direction(v) * coordinates.MetersToEngineUnits,
            Scale = 1f,
            Seed = (uint)_rng.Next(),
            Kind = (byte)kind, Car = (byte)car, Wheel = (byte)wheel,
        };
    }

    private void EmitWheel(int w, in FrameView view, EngineCoordinates coordinates, Span<ParticleSpawnView> area)
    {
        ref readonly EmissionSpawnView n = ref view.Effects.Spawns[w];
        ref readonly SoilStyleView style = ref view.Effects.Styles[w];
        float unit = coordinates.MetersToEngineUnits;
        float radius = (w < 2 ? _frontRadius[0] : _rearRadius[0]);
        if (!(radius > 0f)) radius = DefaultRadius;
        ref readonly EngineTransform hub = ref view.Wheels[w].Hub;
        Vector3 contact = coordinates.ToIsoPosition(hub.Position) - Up * radius;

        Vector3 v = coordinates.ToIsoPosition(view.Tyres.Emissions[w].EjectionVelocity * unit);
        if (!float.IsFinite(v.X) || !float.IsFinite(v.Y) || !float.IsFinite(v.Z)) v = Up;
        Vector3 hz = new(v.X, v.Y, 0f);
        float slip = hz.Length();
        Vector3 back = default;
        if (hub.Rotation.LengthSquared() >= 1e-12f)
        {
            back = -Vector3.Transform(Vector3.UnitX, coordinates.ToIsoRotation(hub.Rotation));
            back.Z = 0f;
        }
        Vector3 dir = slip > 0.3f ? hz / slip : back.LengthSquared() > 1e-6f ? Vector3.Normalize(back) : new Vector3(-1f, 0f, 0f);
        Vector3 side = Vector3.Normalize(Vector3.Cross(Up, dir));

        bool grassy = style.GrassGrainKg > 0f;
        bool muddy = grassy && view.Weather.Look.OffRoadWetness > 0.35f;
        byte flags = (byte)((grassy ? 1 : 0) | (muddy ? 2 : 0));
        byte surface = (byte)view.Tyres.Emissions[w].Surface;
        float speed = MathF.Max(slip, 1.5f);
        if (grassy) speed = MathF.Max(speed, Math.Clamp(v.Z * 0.7f, 0f, 5f));

        foreach (ParticleKind kind in TyreKinds)
        {
            int count = kind switch
            {
                ParticleKind.Smoke => n.Smoke,
                ParticleKind.Steam => n.Steam,
                ParticleKind.Dust => n.Dust,
                ParticleKind.Grain => n.Debris,
                ParticleKind.Sheet => n.Sheets,
                ParticleKind.Clod => grassy ? 0 : n.Clods,
                ParticleKind.Turf => grassy ? n.Clods : 0,
                _ => n.Grass,
            };
            for (int i = 0; i < count; i++)
            {
                if (_count >= area.Length) { _dropped++; continue; }
                Vector3 p, vel;
                float scale = 1f;
                switch (kind)
                {
                    case ParticleKind.Smoke: Puff(contact, v, 0.35f, out p, out vel); break;
                    case ParticleKind.Steam: Puff(contact, 0.5f * v + 0.6f * Up, 0.25f, out p, out vel); break;
                    case ParticleKind.Dust:
                        p = contact + 0.3f * dir + _rng.U(-0.2f, 0.2f) * side + 0.15f * Up;
                        vel = dir * (speed * _rng.U(0.1f, 0.35f)) + Up * _rng.U(0.3f, 1f) + side * _rng.U(-0.5f, 0.5f);
                        break;
                    case ParticleKind.Grain:
                        p = contact + dir * _rng.U(0.05f, 0.3f) + side * _rng.U(-0.16f, 0.16f) + Up * (_rng.U01() * _rng.U01() * 0.35f);
                        vel = Throw(dir, speed, 0.35f, 1.1f, 4f, 42f) + new Vector3(_rng.G(), _rng.G(), 0.5f * _rng.G()) * 0.35f;
                        break;
                    case ParticleKind.Sheet:
                        p = contact + dir * _rng.U(0.1f, 0.3f) + side * _rng.U(-0.13f, 0.13f) + Up * _rng.U(0.02f, 0.25f);
                        vel = Throw(dir, speed, 0.45f, 0.95f, 8f, 38f);
                        break;
                    case ParticleKind.Clod:
                    case ParticleKind.Turf:
                        p = contact + 0.18f * dir + side * _rng.U(-0.13f, 0.13f) + 0.03f * Up;
                        scale = style.SizeMeters * _rng.U(0.6f, 2.2f);
                        vel = Throw(dir, speed, 0.3f, 0.8f, 15f, grassy ? 58f : 45f);
                        break;
                    default:
                        p = contact + dir * _rng.U(0.02f, 0.35f) + side * _rng.U(-0.13f, 0.13f) + Up * _rng.U(0.02f, 0.15f);
                        vel = Throw(dir, speed, 0.3f, 1f, 20f, 68f) + new Vector3(_rng.G(), _rng.G(), 0.5f * _rng.G()) * 0.5f;
                        break;
                }
                area[_count++] = new ParticleSpawnView
                {
                    Position = coordinates.Position(p),
                    Velocity = coordinates.Direction(vel) * unit,
                    Scale = scale,
                    Seed = (uint)_rng.Next(),
                    Kind = (byte)kind, Car = 0, Wheel = (byte)w, Surface = surface, Flags = flags,
                };
            }
        }
    }

    private void Puff(Vector3 origin, Vector3 baseVelocity, float spread, out Vector3 position, out Vector3 velocity)
    {
        Vector3 j = new(_rng.J(), _rng.J(), 0.6f * _rng.J());
        position = origin + 0.04f * j;
        velocity = baseVelocity + j * (spread * (1f + 0.2f * baseVelocity.Length()));
    }

    private Vector3 Throw(Vector3 dir, float speed, float a, float b, float e0, float e1)
    {
        float e = _rng.U(e0, e1) * Deg2Rad;
        float s = speed * _rng.U(a, b);
        float yaw = _rng.U(-0.3f, 0.3f), cy = MathF.Cos(yaw), sy = MathF.Sin(yaw);
        Vector3 h = new(dir.X * cy - dir.Y * sy, dir.X * sy + dir.Y * cy, 0f);
        return h * (MathF.Cos(e) * s) + Up * (MathF.Sin(e) * s);
    }
}
