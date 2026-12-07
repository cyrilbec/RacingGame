using System.Numerics;
using System.Runtime.InteropServices;
using RacingGame.Frontend;
using RacingGame.Host;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Plan 81, prompt 03 : particules publiées par l'hôte (<c>ParticlePublisher</c>, <c>ParticleLooks</c>). Les bornes viennent de
/// <c>contrat-placement.md</c> et <c>contrat-apparences.md</c>, pas du code testé. Chaque scénario compte ses écarts puis échoue une fois
/// (aucune exception de montage). Sortie ISO recalculée par <see cref="EngineCoordinates.ToIsoPosition"/>.
/// </summary>
internal static class ParticuleScenarios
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

    // ------------------------------------------------------------------ gerbes

    private static readonly int[][] SprayBows = [[3, 0, 2, 1], [2, 2, 2, 2]];
    private static readonly int[][] SprayJets = [[1, 2, 0, 4], [1, 1, 1, 1]];
    private static readonly Vector3 OpponentIso = new(20f, 5f, 0f);

    private static void ConfigureSpray(ParticlePublisher publisher)
    {
        publisher.Configure(0, 0.31f, 0.34f);
        publisher.Configure(1, 0.30f, 0.36f);
        publisher.ConfigureWheelOffsets(1, HubIso);
    }

    /// <summary>Joueur à l'origine, adversaire à <paramref name="opponentDistance"/> m devant (cap 0,5 rad), caméra à 1,5 m au-dessus du joueur.</summary>
    private static FrameView[] SprayFrame(EngineAxes axes, out EngineCoordinates coordinates, float opponentDistance, bool puff = true)
    {
        coordinates = new EngineCoordinates(axes);
        FrameView[] views = new FrameView[1];
        ref FrameView v = ref views[0];
        Quaternion yaw = Quaternion.CreateFromAxisAngle(Up, 0.5f);
        v.Body.Position = coordinates.Position(new Vector3(0, 0, 0.5f));
        v.Body.Rotation = coordinates.Rotation(yaw);
        v.Camera.Pose.Position = coordinates.Position(new Vector3(0, 0, 1.5f));
        v.Camera.Pose.Rotation = coordinates.Rotation(Quaternion.Identity);
        for (int w = 0; w < 4; w++) v.Wheels[w].Hub.Position = coordinates.Position(Vector3.Transform(HubIso[w], yaw));
        v.OpponentCount = 1;
        v.Opponents[0].Body.Position = coordinates.Position(new Vector3(opponentDistance, 5f, 0f));
        v.Opponents[0].Body.Rotation = coordinates.Rotation(yaw);
        int total = 0;
        for (int car = 0; car < 2; car++)
        {
            v.SprayCars[car].Velocity = coordinates.Direction(car == 0 ? new Vector3(-12, 3, 0.4f) : new Vector3(-20, -2, 1));
            for (int w = 0; w < 4; w++)
            {
                v.Effects.SprayBowSpawns[4 * car + w] = (ushort)SprayBows[car][w];
                v.Effects.SprayJetSpawns[4 * car + w] = (ushort)SprayJets[car][w];
                total += SprayBows[car][w] + SprayJets[car][w];
            }
        }
        v.Effects.SprayPuffSpawn = puff ? (ushort)total : (ushort)0;
        return views;
    }

    public static void Gerbes()
    {
        Checks c = new("gerbes");
        Quaternion yaw = Quaternion.CreateFromAxisAngle(Up, 0.5f);
        Vector3 forward = Vector3.Transform(Vector3.UnitX, yaw), right = -Vector3.Transform(Vector3.UnitY, yaw);
        foreach ((string name, float distance) in new[] { ("adversaire à 100 m", 100f), ("adversaire à 20 m", 20f) })
        {
            c.Case(name);
            FrameView[] views = SprayFrame(EngineAxes.Godot, out EngineCoordinates co, distance);
            HostBuffers buffers = NewBuffers();
            ParticlePublisher publisher = new();
            ConfigureSpray(publisher);
            publisher.Publish(in views[0], co, buffers);
            ParticleSpawnView[] all = Snapshot(buffers);
            int cars = distance > 80f ? 1 : 2, expected = 0;
            for (int car = 0; car < 2; car++)
                for (int w = 0; w < 4; w++)
                    foreach (ParticleKind kind in new[] { ParticleKind.SprayBow, ParticleKind.SprayJet })
                    {
                        int n = car < cars ? (kind == ParticleKind.SprayBow ? SprayBows : SprayJets)[car][w] : 0;
                        expected += n;
                        c.Equal(all.Count(p => p.Car == car && p.Wheel == w && p.Kind == (byte)kind), n, $"voiture {car} roue {w} {kind}");
                    }
            c.True(expected > 0, "entrée sans gerbe (montage)");
            c.Equal(all.Length, expected, "total publié");
            c.Equal(buffers.ParticleSpawnsDropped, 0, "abandonnées");

            foreach (ParticleSpawnView p in all)
            {
                ParticleKind kind = (ParticleKind)p.Kind;
                int car = p.Car, w = p.Wheel;
                string tag = $"voiture {car} roue {w} {kind}";
                c.True(Finite(p.Position) && Finite(p.Velocity), $"{tag} valeurs non finies");
                c.Near(p.Scale, 1, $"{tag} Scale");
                c.Equal(p.Flags, 0, $"{tag} Flags");
                float r = car == 0 ? (w < 2 ? 0.31f : 0.34f) : (w < 2 ? 0.30f : 0.36f);
                Vector3 centre = car == 0 ? Vector3.Transform(HubIso[w], yaw) : OpponentIso + Vector3.Transform(HubIso[w], yaw);
                Vector3 contact = centre - Up * r;
                Vector3 side = (w & 1) == 0 ? -right : right;
                Vector3 vel = car == 0 ? new Vector3(-12, 3, 0.4f) : new Vector3(-20, -2, 1);
                float speed = vel.Length();
                Vector3 origin, baseV;
                if (kind == ParticleKind.SprayBow)
                {
                    origin = contact + forward * (0.9f * r) + side * 0.15f;
                    baseV = vel * 0.3f + side * (2f + 0.15f * speed) + Up * (1f + 0.05f * speed);
                }
                else
                {
                    origin = contact - forward * (0.4f * r) + Up * (0.6f * r);
                    baseV = vel * 0.85f + Up * (0.08f * speed);
                }
                c.Near((co.ToIsoPosition(p.Position) - origin).Length(), 0, $"{tag} origine", Margin);
                Vector3 v = co.ToIsoPosition(p.Velocity);
                float len = baseV.Length();
                // k libre dans [0,85 ; 1,15] : le meilleur k borné doit laisser un écart dans la dispersion
                float k = Math.Clamp(Vector3.Dot(v, baseV) / (len * len), 0.85f, 1.15f);
                c.Between((v - k * baseV).Length(), 0, 0.15 * len * Math.Sqrt(3) * 0.5 + 1e-4, $"{tag} k·base + dispersion");
            }
        }

        c.Case("SprayPuffSpawn nul");
        {
            FrameView[] views = SprayFrame(EngineAxes.Godot, out EngineCoordinates co, 20f, puff: false);
            HostBuffers buffers = NewBuffers();
            ParticlePublisher publisher = new();
            publisher.Publish(in views[0], co, buffers);
            c.Equal(buffers.ParticleSpawns.Length, 0, "gerbes sans SprayPuffSpawn");
        }
        c.Done();
    }

    // ------------------------------------------------------------------ état

    public static void Etat()
    {
        Checks c = new("état");
        c.Case("déterminisme");
        {
            Rig rig = new(EngineAxes.Godot, 0.6f);
            rig.Step(_ => default);
            ParticlePublisher pa = new(), pb = new();
            HostBuffers ba = NewBuffers(), bb = NewBuffers();
            bool nonEmpty = false, equal = true;
            for (int step = 1; step <= 3; step++)
            {
                rig.Step(w => Counters(w, step));
                pa.Publish(in rig.View[0], rig.Coordinates, ba);
                pb.Publish(in rig.View[0], rig.Coordinates, bb);
                nonEmpty |= ba.ParticleSpawns.Length > 0;
                equal &= MemoryMarshal.AsBytes(ba.ParticleSpawns).SequenceEqual(MemoryMarshal.AsBytes(bb.ParticleSpawns)) && ba.ParticleSpawnsDropped == bb.ParticleSpawnsDropped;
            }
            c.True(nonEmpty, "aucune particule (montage)");
            c.True(equal, "deux éditeurs, mêmes entrées : tampons différents");
        }
        c.Case("Reset");
        {
            Rig rig = new(EngineAxes.Godot, 0.6f);
            rig.Prepare();
            HostBuffers fresh = NewBuffers(), used = NewBuffers();
            new ParticlePublisher().Publish(in rig.View[0], rig.Coordinates, fresh);
            ParticlePublisher publisher = new();
            publisher.Publish(in rig.View[0], rig.Coordinates, used);
            publisher.Publish(in rig.View[0], rig.Coordinates, used);
            publisher.Reset();
            c.Equal(used.ParticleSpawns.Length, fresh.ParticleSpawns.Length, "taille avant la republication");
            publisher.Publish(in rig.View[0], rig.Coordinates, used);
            c.True(fresh.ParticleSpawns.Length > 0, "aucune particule (montage)");
            c.True(MemoryMarshal.AsBytes(fresh.ParticleSpawns).SequenceEqual(MemoryMarshal.AsBytes(used.ParticleSpawns)), "après Reset : graines et positions différentes du départ");
        }
        c.Case("bit 7 de présence absent");
        {
            Rig rig = new(EngineAxes.Godot, 0.6f);
            rig.Prepare();
            HostBuffers buffers = NewBuffers();
            ParticlePublisher publisher = new();
            publisher.Publish(in rig.View[0], rig.Coordinates, buffers);
            c.True(buffers.ParticleSpawns.Length > 0, "aucune particule avec le bit 7 (montage)");
            FrameView[] silent = [rig.View[0]];
            silent[0].Tyres.Presence &= unchecked((byte)~(1 << 7));
            publisher.Publish(in silent[0], rig.Coordinates, buffers);
            c.Equal(buffers.ParticleSpawns.Length, 0, "tampon sans le bit 7");
            c.Equal(buffers.ParticleSpawnsDropped, 0, "abandonnées sans le bit 7");
        }
        c.Case("capacité");
        {
            Rig rig = new(EngineAxes.Godot, 0.6f);
            rig.Prepare();
            HostBuffers full = NewBuffers(), small = NewBuffers(10);
            new ParticlePublisher().Publish(in rig.View[0], rig.Coordinates, full);
            new ParticlePublisher().Publish(in rig.View[0], rig.Coordinates, small);
            int wanted = full.ParticleSpawns.Length;
            c.True(wanted > 10, "moins de 11 particules (montage)");
            c.Equal(small.ParticleSpawns.Length, 10, "écrites à capacité 10");
            c.True(small.ParticleSpawnsDropped > 0, "ParticleSpawnsDropped nul");
            c.Equal(small.ParticleSpawnsDropped, wanted - 10, "abandonnées = demandées - capacité");
            c.True(wanted <= 10 || MemoryMarshal.AsBytes(small.ParticleSpawns).SequenceEqual(MemoryMarshal.AsBytes(full.ParticleSpawns[..10])), "les dix premières ne sont pas celles du tampon complet");
        }
        c.Case("sans allocation");
        {
            Rig rig = new(EngineAxes.Godot, 0.6f);
            rig.Prepare();
            HostBuffers buffers = NewBuffers();
            ParticlePublisher publisher = new();
            for (int i = 0; i < 20; i++) publisher.Publish(in rig.View[0], rig.Coordinates, buffers);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++) publisher.Publish(in rig.View[0], rig.Coordinates, buffers);
            c.Equal(GC.GetAllocatedBytesForCurrentThread() - before, 0, "octets alloués sur 100 publications");
        }
        c.Done();
    }

    // ------------------------------------------------------------------ réglages (plan 82, prompt 06)

    private static int PublishedOver(int densityPercent, int frames)
    {
        Rig rig = new(EngineAxes.Godot, 0.6f);
        rig.Effects.ConfigureDensity(densityPercent);
        rig.Step(_ => default);
        ParticlePublisher publisher = new();
        HostBuffers buffers = NewBuffers();
        int total = 0;
        for (int step = 1; step <= frames; step++)
        {
            rig.Step(w => Counters(w, 0.5 * step));   // moitié du débit : plafonds par image non atteints à 150 %
            publisher.Publish(in rig.View[0], rig.Coordinates, buffers);
            total += buffers.ParticleSpawns.Length;
            if (buffers.ParticleSpawnsDropped != 0) total = -1_000_000;
        }
        return total;
    }

    public static void Reglages()
    {
        Checks c = new("réglages");
        c.Case("densité");
        int low = PublishedOver(25, 12), high = PublishedOver(150, 12);
        c.True(low > 0 && high > 0, "aucune particule (montage ou plafond atteint)");
        if (low > 0) c.Between((double)high / low, 6 * 0.85, 6 * 1.15, "rapport 150 % / 25 %");
        c.Case("Auto en Haut");
        {
            int[] expected = [100, 80, 100, 1];
            HostRenderSetting[] settings = [HostRenderSetting.ParticleDensity, HostRenderSetting.SprayRange, HostRenderSetting.EmitterCapacity, HostRenderSetting.ParticleLighting];
            for (int i = 0; i < settings.Length; i++)
                c.Equal(RenderSettingTable.Effective(settings[i], HostRenderQuality.High, HostRenderSettingValues.Auto), expected[i], $"{settings[i]} effectif");
            c.Equal(PublishedOver(100, 6), PublishedOver(100, 6), "déterminisme");
            Rig a = new(EngineAxes.Godot, 0.6f), b = new(EngineAxes.Godot, 0.6f);
            b.Effects.ConfigureDensity(100);
            a.Prepare(); b.Prepare();
            HostBuffers ba = NewBuffers(), bb = NewBuffers();
            ParticlePublisher pa = new(), pb = new();
            pb.ConfigureSprayRange(80);
            pa.Publish(in a.View[0], a.Coordinates, ba);
            pb.Publish(in b.View[0], b.Coordinates, bb);
            c.True(ba.ParticleSpawns.Length > 0 && MemoryMarshal.AsBytes(ba.ParticleSpawns).SequenceEqual(MemoryMarshal.AsBytes(bb.ParticleSpawns)), "publication à valeurs par défaut différente");
            ParticleLookView[] def = new ParticleLookView[ParticleKinds.Count];
            ParticleLooks.Fill(def, 100, true);
            c.True(MemoryMarshal.AsBytes(ParticleLooks.All).SequenceEqual(MemoryMarshal.AsBytes(def.AsSpan())), "table d'apparences à 100 % / éclairée différente de la table de base");
        }
        c.Case("portée des gerbes");
        foreach ((float range, bool near, bool far) in new[] { (40f, true, false), (80f, true, true) })
        {
            FrameView[] views = SprayFrame(EngineAxes.Godot, out EngineCoordinates co, 60f);
            HostBuffers buffers = NewBuffers();
            ParticlePublisher publisher = new();
            ConfigureSpray(publisher);
            publisher.ConfigureSprayRange(range);
            publisher.Publish(in views[0], co, buffers);
            ParticleSpawnView[] all = Snapshot(buffers);
            c.True(all.Any(p => p.Car == 0) == near, $"portée {range} : gerbes de la voiture proche");
            c.True(all.Any(p => p.Car == 1) == far, $"portée {range} : gerbes de la voiture à 60 m");
        }
        c.Case("capacité et éclairage");
        {
            ParticleLookView[] basis = new ParticleLookView[ParticleKinds.Count], doubled = new ParticleLookView[ParticleKinds.Count], dark = new ParticleLookView[ParticleKinds.Count];
            ParticleLooks.Fill(basis, 100, true);
            ParticleLooks.Fill(doubled, 200, true);
            ParticleLooks.Fill(dark, 100, false);
            for (int i = 0; i < basis.Length; i++)
            {
                c.Equal(doubled[i].CapacityPerEmitter, 2 * basis[i].CapacityPerEmitter, $"genre {i} capacité doublée");
                bool six = (ParticleKind)i is ParticleKind.Dust or ParticleKind.Grain or ParticleKind.Sheet or ParticleKind.Clod or ParticleKind.Turf or ParticleKind.Shred;
                c.Equal(dark[i].Lit, six ? 0 : basis[i].Lit, $"genre {i} éclairage coupé");
            }
        }
        c.Done();
    }

    // ------------------------------------------------------------------ apparences

    public static void Apparences()
    {
        Checks c = new("apparences");
        ReadOnlySpan<ParticleLookView> all = ParticleLooks.All;
        c.Case("table");
        c.Equal(all.Length, ParticleKinds.Count, "nombre de lignes");
        for (int i = 0; i < all.Length; i++)
        {
            c.Equal(all[i].Kind, i, $"ligne {i} Kind");
            c.True(all[i].LifetimeSeconds > 0, $"ligne {i} durée de vie nulle");
        }
        if (all.Length == ParticleKinds.Count)
        {
            Row(c, all[(int)ParticleKind.Smoke], "Smoke", 0, 0, 0, 0, 1.8f, 0.3f, 0.7f, 0.8f, 1.6f, 1, 0.5f, 0.9f, 0.4f, 0.35f, 1.6f, 3.2f, 0.8f, 20, 1, 1, 0, 0, new(1, 1, 1), 220);
            Row(c, all[(int)ParticleKind.Grain], "Grain", 1, 1, 1, 2, 1.8f, 0.3f, -9.81f, 0.5f, 4, 1, 0.5f, 1.8f, 1, 0.35f, 1, 1, 1, 0, 0.7f, 1.2f, 0, 0, new(1, 1, 1), 12000);
            Row(c, all[(int)ParticleKind.Clod], "Clod", 2, 2, 1, 2, 3.0f, 0, -9.81f, 0, 0, 0.007f, 1, 1, 1, 0.85f, 1, 0, 1, 0, 0.75f, 1.15f, 0.12f, 0.9f, new(1, 1, 1), 1500);
            Row(c, all[(int)ParticleKind.SprayBow], "SprayBow", 0, 0, 0, 1, 0.6f, 0.3f, -9.8f, 0, 0, 1, 0.35f, 0.7f, 0.6f, 0.4f, 1.3f, 1.9f, 0.45f, 0, 1, 1, 0, 0, new(0.92f, 0.96f, 1), 3000);
        }
        c.Done();
    }

    private static void Row(Checks c, in ParticleLookView l, string name, int shape, int collision, int lit, int fade, float life, float random, float gravity,
        float dampMin, float dampMax, float baseSize, float scaleMin, float scaleMax, float sizeStart, float sizeMidT, float sizeMid, float sizeEnd,
        float opacity, float spin, float shadeMin, float shadeMax, float bounce, float friction, Vector3 color, int capacity)
    {
        c.Case(name);
        c.Equal(l.Shape, shape, "Shape"); c.Equal(l.Collision, collision, "Collision"); c.Equal(l.Lit, lit, "Lit"); c.Equal(l.Fade, fade, "Fade");
        c.Near(l.LifetimeSeconds, life, "LifetimeSeconds"); c.Near(l.LifetimeRandomness01, random, "LifetimeRandomness01"); c.Near(l.GravityMps2, gravity, "GravityMps2");
        c.Near(l.DampingMin, dampMin, "DampingMin"); c.Near(l.DampingMax, dampMax, "DampingMax");
        c.Near(l.BaseSizeMeters, baseSize, "BaseSizeMeters"); c.Near(l.ScaleMin, scaleMin, "ScaleMin"); c.Near(l.ScaleMax, scaleMax, "ScaleMax");
        c.Near(l.SizeStart, sizeStart, "SizeStart"); c.Near(l.SizeMidT, sizeMidT, "SizeMidT"); c.Near(l.SizeMid, sizeMid, "SizeMid"); c.Near(l.SizeEnd, sizeEnd, "SizeEnd");
        c.Near(l.OpacityPeak, opacity, "OpacityPeak"); c.Near(l.SpinDegPerSecondMax, spin, "SpinDegPerSecondMax");
        c.Near(l.ShadeMin, shadeMin, "ShadeMin"); c.Near(l.ShadeMax, shadeMax, "ShadeMax"); c.Near(l.Bounce, bounce, "Bounce"); c.Near(l.Friction, friction, "Friction");
        c.Near(l.ColorLinear.X, color.X, "Color.X"); c.Near(l.ColorLinear.Y, color.Y, "Color.Y"); c.Near(l.ColorLinear.Z, color.Z, "Color.Z");
        c.Equal(l.CapacityPerEmitter, capacity, "CapacityPerEmitter");
    }
}
