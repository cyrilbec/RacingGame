using RacingGame.Physics;
using System.Numerics;
using System.Runtime.InteropServices;
using RacingGame.Frontend;
using RacingGame.Host;
using RacingGame.Session;

namespace RacingGame.Harness;

/// <summary>
/// Plan 81, prompt 03 : particules publiées par l'hôte (<c>ParticlePublisher</c>, <c>ParticleLooks</c>). Les bornes viennent de
/// <c>contrat-placement.md</c> et <c>contrat-apparences.md</c>, pas du code testé. Chaque scénario compte ses écarts puis échoue une fois
/// (aucune exception de montage). Sortie ISO recalculée par <see cref="EngineCoordinates.ToIsoPosition"/>.
/// </summary>
public static partial class ParticuleScenarios
{
    private const float Dt = 0.02f, Margin = 1e-4f, Radius = 0.33f;
    private static readonly Vector3 Up = new(0, 0, 1);

    private sealed class Checks(string domain)
    {
        private readonly List<string> _failures = [];
        private string _case = "";
        public void Case(string name) => _case = name;
        public void True(bool ok, string what) { if (!ok) _failures.Add($"{_case} / {what}"); }
        public void Equal(long actual, long expected, string what) { if (actual != expected) _failures.Add($"{_case} / {what} : {actual} au lieu de {expected}"); }
        public void Near(double actual, double expected, string what, double tolerance = 1e-5)
        {
            if (!(Math.Abs(actual - expected) <= tolerance)) _failures.Add($"{_case} / {what} : {actual:R} au lieu de {expected:R}");
        }
        public void Between(double actual, double min, double max, string what)
        {
            if (!(actual >= min && actual <= max)) _failures.Add($"{_case} / {what} : {actual:R} hors de [{min:R} ; {max:R}]");
        }
        public void Done()
        {
            if (_failures.Count > 0)
                throw new InvalidOperationException($"particules {domain} : {_failures.Count} écart(s) : {string.Join(" ; ", _failures.Take(14))}");
        }
    }

    // ------------------------------------------------------------------ montage

    private static readonly Vector3[] HubIso = [new(1.3f, 0.8f, Radius), new(1.3f, -0.8f, Radius), new(-1.3f, 0.8f, Radius), new(-1.3f, -0.8f, Radius)];
    private static readonly Vector3[] VelocityIso = [new(-9, 3, 1.2f), new(-6, -4, 0.5f), new(2, 7, 2), new(-12, -1, 0)];
    private static readonly int[] Surfaces = [(int)HostSurfaceKind.Sand, (int)HostSurfaceKind.TarmacDry, (int)HostSurfaceKind.Grass, (int)HostSurfaceKind.Gravel];

    /// <summary>Vue et éditeur d'émissions d'une voiture : mêmes entrées ISO convertibles dans n'importe quel repère.</summary>
    private sealed class Rig(EngineAxes axes, float wetness, Vector3[]? velocityIso = null)
    {
        public readonly EngineCoordinates Coordinates = new(axes);
        public readonly FrameView[] View = new FrameView[1];
        private readonly EffectsPublisher _effects = new();
        public EffectsPublisher Effects => _effects;
        private readonly Vector3[] _velocity = velocityIso ?? VelocityIso;

        public EffectsView Step(Func<int, TireEmissionView> counters)
        {
            ref FrameView v = ref View[0];
            v.Tyres.Presence |= 1 << 7;
            v.Weather.Look.OffRoadWetness = wetness;
            Quaternion yaw = Quaternion.CreateFromAxisAngle(Up, 0.5f);
            for (int w = 0; w < 4; w++)
            {
                v.Wheels[w].Hub.Position = Coordinates.Position(HubIso[w]);
                v.Wheels[w].Hub.Rotation = Coordinates.Rotation(yaw);
                TireEmissionView e = counters(w);
                e.Surface = Surfaces[w];
                e.EjectionVelocity = Coordinates.Direction(_velocity[w]);
                v.Tyres.Emissions[w] = e;
            }
            PublishedStep none = default;
            FrameContext context = new(in none, in none, 1f, Dt, Coordinates, false, 1f, in v);
            _effects.Publish(in context, ref v);
            return v.Effects;
        }

        /// <summary>Deux images : la première fixe la référence des compteurs, la seconde émet.</summary>
        public EffectsView Prepare(int step = 1)
        {
            Step(_ => default);
            return Step(w => Counters(w, step));
        }
    }

    /// <summary>Compteurs cumulés : sable (grains, nappes, fumée, vapeur, poussière), bitume (fumée), herbe et gravier (débris).</summary>
    private static TireEmissionView Counters(int wheel, double step) => wheel switch
    {
        0 => new TireEmissionView { RubberSmokeKg = 0.0046 * step, SteamKg = 0.0105 * step, SoilDustKg = 0.0105 * step, SoilDebrisKg = 0.12 * step },
        1 => new TireEmissionView { RubberSmokeKg = 0.0046 * step },
        _ => new TireEmissionView { SoilDebrisKg = 0.12 * step },
    };

    private static ParticleSpawnView[] Snapshot(HostBuffers buffers) => buffers.ParticleSpawns.ToArray();
    private static HostBuffers NewBuffers(int capacity = HostBufferLimits.ParticleSpawnCapacity) => new(16, 0, 0, capacity);

    private static ushort Count(in EmissionSpawnView s, ParticleKind kind, bool grassy) => kind switch
    {
        ParticleKind.Smoke => s.Smoke,
        ParticleKind.Steam => s.Steam,
        ParticleKind.Dust => s.Dust,
        ParticleKind.Grain => s.Debris,
        ParticleKind.Sheet => s.Sheets,
        ParticleKind.Clod => grassy ? (ushort)0 : s.Clods,
        ParticleKind.Turf => grassy ? s.Clods : (ushort)0,
        ParticleKind.Shred => s.Grass,
        _ => 0,
    };

    private static readonly ParticleKind[] Published =
        [ParticleKind.Smoke, ParticleKind.Steam, ParticleKind.Dust, ParticleKind.Grain, ParticleKind.Sheet, ParticleKind.Clod, ParticleKind.Turf, ParticleKind.Shred];

    // ------------------------------------------------------------------ pneus

    /// <summary>Boîte (avant, côté, haut) autour du contact, dans le repère de la direction d'éjection.</summary>
    private readonly record struct Box(float AMin, float AMax, float BAbs, float CMin, float CMax);

    private static Box BoxOf(ParticleKind kind) => kind switch
    {
        ParticleKind.Dust => new(0.3f, 0.3f, 0.2f, 0.15f, 0.15f),
        ParticleKind.Grain => new(0.05f, 0.3f, 0.16f, 0, 0.35f),
        ParticleKind.Sheet => new(0.1f, 0.3f, 0.13f, 0.02f, 0.25f),
        ParticleKind.Clod or ParticleKind.Turf => new(0.18f, 0.18f, 0.13f, 0.03f, 0.03f),
        _ => new(0.02f, 0.35f, 0.13f, 0.02f, 0.15f),   // Shred
    };

    private static bool Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

    public static void Pneus()
    {
        Checks c = new("pneus");
        foreach (float wetness in new[] { 0.1f, 0.6f })
        {
            c.Case($"humidité {wetness}");
            Rig rig = new(EngineAxes.Godot, wetness);
            EffectsView fx = rig.Prepare();
            HostBuffers buffers = NewBuffers();
            ParticlePublisher publisher = new();
            publisher.Publish(in rig.View[0], rig.Coordinates, buffers);
            ParticleSpawnView[] all = Snapshot(buffers);
            EngineCoordinates co = rig.Coordinates;

            // nombres par genre et roue
            int total = 0;
            for (int w = 0; w < 4; w++)
            {
                bool grassy = fx.Styles[w].GrassGrainKg > 0;
                foreach (ParticleKind kind in Published)
                {
                    int expected = Count(in fx.Spawns[w], kind, grassy);
                    total += expected;
                    c.Equal(all.Count(p => p.Wheel == w && p.Kind == (byte)kind), expected, $"roue {w} {kind}");
                }
            }
            c.True(total > 0, "entrée sans émission (montage)");
            c.Equal(all.Length, total, "total publié");
            c.Equal(buffers.ParticleSpawnsDropped, 0, "abandonnées");

            // ordre : voiture, roue, genre
            for (int i = 1; i < all.Length; i++)
            {
                long a = Key(all[i - 1]), b = Key(all[i]);
                if (a > b) { c.True(false, $"ordre rompu à l'indice {i}"); break; }
            }

            foreach (ParticleSpawnView p in all)
            {
                int w = p.Wheel;
                ParticleKind kind = (ParticleKind)p.Kind;
                bool grassy = fx.Styles[w].GrassGrainKg > 0, muddy = grassy && wetness > 0.35f;
                c.Equal(p.Car, 0, $"{kind} voiture");
                c.Equal(p.Surface, Surfaces[w], $"{kind} roue {w} surface");
                c.Equal(p.Flags, (grassy ? 1 : 0) | (muddy ? 2 : 0), $"{kind} roue {w} Flags");
                c.True(Finite(p.Position) && Finite(p.Velocity), $"{kind} roue {w} valeurs non finies");

                Vector3 contact = HubIso[w] - Up * Radius;
                Vector3 d = co.ToIsoPosition(p.Position) - contact;
                Vector3 v = VelocityIso[w];
                Vector3 hz = new(v.X, v.Y, 0);
                Vector3 dir = hz / hz.Length();
                Vector3 side = new(-dir.Y, dir.X, 0);
                if (kind is ParticleKind.Smoke or ParticleKind.Steam)
                {
                    c.True(Math.Abs(d.X) <= 0.04f + Margin && Math.Abs(d.Y) <= 0.04f + Margin && Math.Abs(d.Z) <= 0.024f + Margin, $"{kind} roue {w} hors de la bouffée ±0,04 m ({d})");
                }
                else
                {
                    Box box = BoxOf(kind);
                    float a = Vector3.Dot(d, dir), b = Vector3.Dot(d, side);
                    bool inside = a >= box.AMin - Margin && a <= box.AMax + Margin && Math.Abs(b) <= box.BAbs + Margin && d.Z >= box.CMin - Margin && d.Z <= box.CMax + Margin;
                    c.True(inside, $"{kind} roue {w} hors de sa boîte (avant {a:0.####}, côté {b:0.####}, haut {d.Z:0.####})");
                }

                // Scale : mottes dans SizeMeters × [0,6 ; 2,2], 1 ailleurs
                if (kind is ParticleKind.Clod or ParticleKind.Turf)
                    c.Between(p.Scale, fx.Styles[w].SizeMeters * 0.6 - 1e-4, fx.Styles[w].SizeMeters * 2.2 + 1e-4, $"{kind} roue {w} Scale");
                else c.Near(p.Scale, 1, $"{kind} roue {w} Scale");

                // élévation et cap de Throw, lisibles seulement sans bruit ajouté : nappes, mottes
                if (kind is ParticleKind.Sheet or ParticleKind.Clod or ParticleKind.Turf)
                {
                    (double e0, double e1) = kind switch { ParticleKind.Sheet => (8.0, 38.0), ParticleKind.Clod => (15.0, 45.0), _ => (15.0, 58.0) };
                    Vector3 vel = co.ToIsoPosition(p.Velocity);
                    double horizontal = Math.Sqrt(vel.X * vel.X + vel.Y * vel.Y);
                    double elevation = Math.Atan2(vel.Z, horizontal) * 180.0 / Math.PI;
                    c.Between(elevation, e0 - 0.05, e1 + 0.05, $"{kind} roue {w} élévation (°)");
                    double heading = Math.Abs(Math.Atan2(vel.X * dir.Y - vel.Y * dir.X, vel.X * dir.X + vel.Y * dir.Y));
                    c.Between(heading, 0, 0.3 + 1e-3, $"{kind} roue {w} cap (rad)");
                }
            }
        }
        c.Done();
    }

    private static long Key(in ParticleSpawnView p) => ((long)p.Car << 16) | ((long)p.Wheel << 8) | p.Kind;

    // ------------------------------------------------------------------ repères

    public static void Reperes()
    {
        Checks c = new("repères");
        // roue 3 lente : exerce la direction déduite de la rotation du moyeu
        Vector3[] velocities = [VelocityIso[0], VelocityIso[1], VelocityIso[2], new(0.1f, 0.05f, 0.2f)];
        Rig godot = new(EngineAxes.Godot, 0.6f, velocities), unreal = new(EngineAxes.Unreal, 0.6f, velocities);
        godot.Prepare(); unreal.Prepare();
        HostBuffers bg = NewBuffers(), bu = NewBuffers();
        new ParticlePublisher().Publish(in godot.View[0], godot.Coordinates, bg);
        new ParticlePublisher().Publish(in unreal.View[0], unreal.Coordinates, bu);
        ParticleSpawnView[] g = Snapshot(bg), u = Snapshot(bu);
        c.Case("Godot et Unreal");
        c.True(g.Length > 0, "aucune particule (montage)");
        c.Equal(u.Length, g.Length, "nombre de particules");
        for (int i = 0; i < Math.Min(g.Length, u.Length); i++)
        {
            ParticleSpawnView a = g[i], b = u[i];
            if (a.Kind != b.Kind || a.Car != b.Car || a.Wheel != b.Wheel || a.Surface != b.Surface || a.Flags != b.Flags || a.Seed != b.Seed)
            { c.True(false, $"indice {i} : genre, graine ou étiquette différents"); break; }
            c.Near(b.Scale, a.Scale, $"indice {i} Scale", 1e-6);
            Vector3 isoPosition = godot.Coordinates.ToIsoPosition(a.Position);
            Vector3 expectedPosition = unreal.Coordinates.Position(isoPosition);
            Vector3 isoVelocity = godot.Coordinates.ToIsoPosition(a.Velocity);
            Vector3 expectedVelocity = unreal.Coordinates.Direction(isoVelocity) * unreal.Coordinates.MetersToEngineUnits;
            double dp = (b.Position - expectedPosition).Length(), dv = (b.Velocity - expectedVelocity).Length();
            if (dp > 1e-3) { c.True(false, $"indice {i} position à {dp:0.####} cm"); break; }
            if (dv > 1e-3 + 1e-6 * expectedVelocity.Length()) { c.True(false, $"indice {i} vitesse à {dv:0.####} cm/s"); break; }
        }
        c.Case("gerbes Godot et Unreal");
        {
            FrameView[] vg = SprayFrame(EngineAxes.Godot, out EngineCoordinates cg, 20f), vu = SprayFrame(EngineAxes.Unreal, out EngineCoordinates cu, 20f);
            HostBuffers sg = NewBuffers(), su = NewBuffers();
            ParticlePublisher pg = new(), pu = new();
            ConfigureSpray(pg); ConfigureSpray(pu);
            pg.Publish(in vg[0], cg, sg);
            pu.Publish(in vu[0], cu, su);
            ParticleSpawnView[] a = Snapshot(sg), b = Snapshot(su);
            c.True(a.Length > 0, "aucune gerbe (montage)");
            c.Equal(b.Length, a.Length, "nombre de gerbes");
            for (int i = 0; i < Math.Min(a.Length, b.Length); i++)
            {
                if (a[i].Kind != b[i].Kind || a[i].Car != b[i].Car || a[i].Wheel != b[i].Wheel || a[i].Seed != b[i].Seed)
                { c.True(false, $"gerbe {i} : genre, graine ou étiquette différents"); break; }
                double dp = (b[i].Position - cu.Position(cg.ToIsoPosition(a[i].Position))).Length();
                double dv = (b[i].Velocity - cu.Direction(cg.ToIsoPosition(a[i].Velocity)) * cu.MetersToEngineUnits).Length();
                if (dp > 1e-3 || dv > 1e-3 + 1e-6 * b[i].Velocity.Length()) { c.True(false, $"gerbe {i} : position à {dp:0.####}, vitesse à {dv:0.####}"); break; }
            }
        }
        c.Done();
    }

}
