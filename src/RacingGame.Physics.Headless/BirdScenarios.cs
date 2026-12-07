using System.Diagnostics;
using System.Numerics;
using RacingGame.Frontend.Wildlife;
using RacingGame.Host;
using RacingGame.Host.Wildlife;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Plan 64, prompt 02 : comportement des oiseaux (<c>contrat-comportement.md</c>) sur des définitions construites en code, échantillons de trafic
/// à 20 Hz. Les oiseaux d'un groupe sont lus à l'indice de leur point (un seul groupe : <c>Evaluate</c> les rend dans l'ordre des points).
/// </summary>
internal static class BirdScenarios
{
    private const double Dt = .05;
    private const float Speed = 55f;
    private const int Ibis = 0, Vulture = 1;
    private static readonly Vector3 Viewer = new(0f, 0f, 1.5f);

    private static readonly BirdSpecies[] Species =
    [
        new("white_ibis", BirdKind.Ground, 1.4f, 18f, 15f, 11f, 12f, .5f, 25f, 45f, 3.5f, .2f, 60f, .95f, .60f),
        new("turkey_vulture", BirdKind.Soar, 0f, 0f, 0f, 11f, 90f, 0f, 0f, 0f, 1.5f, .9f, 30f, 1.70f, .70f),
    ];

    private delegate WildlifeCar CarAt(double time, int index);

    /// <summary>Un site de <paramref name="count"/> points à moins de 3 m de <paramref name="center"/>.</summary>
    private static BirdSite Site(Vector3 center, int count)
    {
        BirdSpot[] spots = new BirdSpot[count];
        float[] radii = [1f, 2f, 2.8f];
        for (int i = 0; i < count; i++)
        {
            float a = i * MathF.Tau / count;
            spots[i] = new BirdSpot(center + new Vector3(MathF.Cos(a), MathF.Sin(a), 0f) * radii[i % 3], a);
        }
        return new BirdSite(spots);
    }

    private static BirdWorldDefinition Definition(int groups, int birds, bool alternate, float spacing = 100f, SoarArea? soar = null) =>
        new(Species,
            [.. Enumerable.Range(0, groups).Select(g => new BirdGroup($"g{g}", Ibis, Site(new(g * spacing, 15f, 0f), birds),
                alternate ? Site(new(g * spacing + 60f, 45f, 0f), birds) : null))],
            soar is null ? [] : [soar], 1234);

    private static BirdWorld NewWorld(BirdWorldDefinition definition, HostBirdDensity density = HostBirdDensity.Normal, float rain = 0f)
    {
        BirdWorld world = new(definition, density);
        world.Reset(rain);
        return world;
    }

    /// <summary>Une voiture à 55 m/s le long de +X sur la droite <paramref name="y"/> : départ à x = -300 à <paramref name="start"/>, hors de portée avant et après la fenêtre.</summary>
    private static CarAt Pass(float y, double start = 0, double length = 12) => (t, _) => t >= start && t < start + length
        ? new WildlifeCar(new(-300f + Speed * (float)(t - start), y, 0f), new(Speed, 0f, 0f))
        : new WildlifeCar(new(-5000f, 5000f, 0f), Vector3.Zero);

    private static void StepOnce(BirdWorld world, ref WildlifeTrafficSample sample, int tick, int cars, CarAt car, float rain, Vector3 wind)
    {
        double t = tick * Dt;
        sample.Attempt = 1;
        sample.Tick = tick;
        sample.TimeSeconds = t;
        sample.CarCount = (byte)cars;
        for (int i = 0; i < cars; i++) sample.Cars[i] = car(t, i);
        world.Step(in sample, rain, wind);
    }

    /// <summary>Avance jusqu'à <paramref name="until"/> (inclus) ; <paramref name="each"/> reçoit le temps de chaque échantillon.</summary>
    private static void StepTo(BirdWorld world, ref int tick, double until, CarAt car, float rain = 0f, Vector3 wind = default, Action<double>? each = null, int cars = 1)
    {
        WildlifeTrafficSample sample = default;
        for (; tick * Dt <= until + 1e-9; tick++)
        {
            StepOnce(world, ref sample, tick, cars, car, rain, wind);
            each?.Invoke(tick * Dt);
        }
    }

    private static BirdPose[] Poses(BirdWorld world, double time, int expected, string what, Vector3? viewer = null)
    {
        BirdPose[] buffer = new BirdPose[512];
        int n = world.Evaluate(time, viewer ?? Viewer, buffer);
        Require(n == expected, $"{what} : {n} poses à t = {time:F2} s (attendu {expected})");
        return buffer[..n];
    }

    public static void Envol()
    {
        BirdWorld world = NewWorld(Definition(1, 12, false));
        CarAt car = Pass(0f);
        double te = double.NaN;
        int tick = 0;
        StepTo(world, ref tick, 5, car, each: t => { if (double.IsNaN(te) && world.FlushCount(0) > 0) te = t; });
        Require(!double.IsNaN(te), "le groupe ne s'envole pas au passage à y = 0 et 55 m/s");
        float x = -300f + Speed * (float)te;
        Console.WriteLine($"    envol à t = {te:F2} s, voiture en x = {x:F1} m");
        Require(x >= -85f && x <= -65f, $"envol avec la voiture en x = {x:F1} m (attendu entre -85 et -65)");
        Require(world.FlushCount(0) == 1, $"FlushCount {world.FlushCount(0)} (attendu 1 sur un seul passage)");
        Require(world.State(0) == BirdGroupState.Airborne, $"état {world.State(0)} à l'envol (attendu Airborne)");
        // Après le délai maximal (stagger) et 0,2 s, tous sont en vol.
        BirdWorld again = NewWorld(Definition(1, 12, false));
        int tickAgain = 0;
        StepTo(again, ref tickAgain, te + Species[Ibis].StaggerSeconds + .2, car);
        BirdPose[] poses = Poses(again, tickAgain * Dt - Dt, 12, "après stagger + 0,2 s");
        Require(poses.All(p => p.Mesh == 1), $"{poses.Count(p => p.Mesh == 0)} oiseaux encore posés à stagger + 0,2 s après l'envol");
        Require(poses.All(p => p.Species == Ibis), "indice d'espèce erroné");
    }

    public static void Passages()
    {
        // Loin : ni alerte ni envol.
        BirdWorld far = NewWorld(Definition(1, 12, false));
        int tick = 0;
        BirdGroupState worstFar = BirdGroupState.Calm;
        StepTo(far, ref tick, 12, Pass(-100f), each: _ => worstFar = (BirdGroupState)Math.Max((int)worstFar, (int)far.State(0)));
        Require(worstFar == BirdGroupState.Calm && far.FlushCount(0) == 0, $"passage à y = -100 : état {worstFar}, {far.FlushCount(0)} envols (attendu Calm, 0)");
        Require(Poses(far, 12, 12, "passage à y = -100").All(p => p.Mesh == 0), "des oiseaux volent après un passage à 115 m");

        // À 30 m du centre : alerte sans envol.
        BirdWorld mid = NewWorld(Definition(1, 12, false));
        tick = 0;
        bool alert = false, airborne = false;
        StepTo(mid, ref tick, 12, Pass(-15f), each: _ =>
        {
            alert |= mid.State(0) == BirdGroupState.Alert;
            airborne |= mid.State(0) is BirdGroupState.Airborne or BirdGroupState.Landing;
        });
        Require(alert, "passage à y = -15 : aucune alerte");
        Require(!airborne && mid.FlushCount(0) == 0, $"passage à y = -15 : envol ({mid.FlushCount(0)}) alors que l'alerte seule est attendue");
        Require(Poses(mid, 12, 12, "passage à y = -15").All(p => p.Mesh == 0), "des oiseaux volent après une simple alerte");
    }

    private static BirdPose[] AfterFlush(double seconds, Vector3 wind, out BirdSite home, bool alternate = false)
    {
        BirdWorldDefinition definition = Definition(1, 12, alternate);
        home = definition.Groups[0].Home;
        BirdWorld world = NewWorld(definition);
        CarAt car = Pass(0f);
        double te = double.NaN;
        int tick = 0;
        StepTo(world, ref tick, 5, car, 0f, wind, t => { if (double.IsNaN(te) && world.FlushCount(0) > 0) te = t; });
        Require(!double.IsNaN(te), "aucun envol (vent " + wind + ")");
        BirdWorld fresh = NewWorld(definition);
        tick = 0;
        StepTo(fresh, ref tick, te + seconds, car, 0f, wind);
        return Poses(fresh, (tick - 1) * Dt, 12, "après l'envol");
    }

    public static void Fuite()
    {
        BirdPose[] poses = AfterFlush(1.5, default, out BirdSite home);
        for (int i = 0; i < poses.Length; i++)
            Require(poses[i].PositionMeters.Y > home.Spots[i].PositionMeters.Y,
                $"oiseau {i} : y {poses[i].PositionMeters.Y:F2} m, 1,5 s après l'envol, pas au-delà de son point ({home.Spots[i].PositionMeters.Y:F2} m)");
        Require(poses.All(p => p.Mesh == 1 && p.PositionMeters.Z > 0f), "en fuite, tous doivent voler au-dessus du sol");
    }

    public static void Vent()
    {
        static float MeanX(BirdPose[] poses, BirdSite home) =>
            poses.Select((p, i) => p.PositionMeters.X - home.Spots[i].PositionMeters.X).Average();
        float calm = MeanX(AfterFlush(1.5, default, out BirdSite home), home);
        float wind = MeanX(AfterFlush(1.5, new Vector3(8f, 0f, 0f), out home), home);
        Console.WriteLine($"    déplacement moyen selon x à 1,5 s : {calm:F2} m sans vent, {wind:F2} m avec 8 m/s de vent soufflant vers +x");
        Require(wind < calm, $"le déplacement moyen selon x ({wind:F2} m) n'est pas inférieur à celui sans vent ({calm:F2} m)");
    }

    public static void Retour()
    {
        foreach (bool alternate in new[] { false, true })
        {
            BirdWorldDefinition definition = Definition(1, 12, alternate);
            BirdSite target = alternate ? definition.Groups[0].Alternate! : definition.Groups[0].Home;
            BirdWorld world = NewWorld(definition);
            CarAt car = Pass(0f);
            double te = double.NaN;
            int tick = 0;
            StepTo(world, ref tick, 8, car, each: t => { if (double.IsNaN(te) && world.FlushCount(0) > 0) te = t; });
            Require(!double.IsNaN(te), "aucun envol avant le retour");
            double end = te + Species[Ibis].CalmMaxSeconds + 25;
            StepTo(world, ref tick, end, car);
            string label = alternate ? "avec alternate" : "sans alternate";
            Require(world.State(0) == BirdGroupState.Calm, $"{label} : état {world.State(0)} à calmMax + 25 s après l'envol (attendu Calm)");
            BirdPose[] poses = Poses(world, (tick - 1) * Dt, 12, label);
            for (int i = 0; i < poses.Length; i++)
            {
                float miss = Vector3.Distance(poses[i].PositionMeters, target.Spots[i].PositionMeters);
                Require(miss <= .05f && poses[i].Mesh == 0, $"{label} : oiseau {i} à {miss:F3} m de son point (Mesh {poses[i].Mesh}) ; attendu 0,05 m, posé");
            }
        }
    }

    public static void Accoutumance()
    {
        BirdWorld world = NewWorld(Definition(1, 12, false));
        // Trois envols à 60 s d'intervalle ; la voiture disparaît juste après l'envol (aucune menace en vol).
        CarAt car = (t, i) =>
        {
            double phase = t % 60;
            return phase < 6.2 ? new WildlifeCar(new(-300f + Speed * (float)phase, 0f, 0f), new(Speed, 0f, 0f)) : new WildlifeCar(new(-5000f, 5000f, 0f), Vector3.Zero);
        };
        int tick = 0;
        float[] after = new float[3];
        for (int pass = 0; pass < 3; pass++)
        {
            StepTo(world, ref tick, pass * 60 + 7, car);
            after[pass] = world.Habituation(0);
        }
        Console.WriteLine($"    accoutumance après chaque passage : {after[0]:F3} ; {after[1]:F3} ; {after[2]:F3} ({world.FlushCount(0)} envols)");
        Require(world.FlushCount(0) >= 3, $"{world.FlushCount(0)} envols pour 3 passages");
        Require(after[0] > .1f && after[1] > after[0] * .8f, "l'accoutumance doit croître à chaque envol");
        Require(after[2] >= .3f && after[2] <= .6f, $"accoutumance {after[2]:F3} après 3 envols espacés de 60 s (attendu entre 0,3 et 0,6)");
    }

    public static void Continuite()
    {
        foreach (double second in new[] { 3.0, 15, 30, 50, 62, 68, 75 })
        {
            BirdWorld world = NewWorld(Definition(1, 12, true));
            // Premier passage à t = 0, second à t = second.
            CarAt car = (t, i) => t >= second ? Pass(0f, second)(t, i) : Pass(0f)(t, i);
            BirdPose[] last = new BirdPose[64], now = new BirdPose[64];
            WildlifeTrafficSample sample = default;
            int lastCount = -1;
            float worst = 0f;
            int steps = (int)((second + 90) * 120);
            for (int n = 0; n < steps; n++)
            {
                double t = n / 120d;
                if (n % 6 == 0) StepOnce(world, ref sample, n / 6, 1, car, 0f, default);
                int count = world.Evaluate(t, Viewer, now);
                Require(count == 12, $"continuité (second passage à {second:F0} s) : {count} poses à t = {t:F3} s (attendu 12)");
                if (lastCount == 12)
                    for (int i = 0; i < count; i++)
                    {
                        float jump = Vector3.Distance(now[i].PositionMeters, last[i].PositionMeters);
                        worst = MathF.Max(worst, jump);
                        Require(jump <= .4f, $"continuité (second passage à {second:F0} s) : l'oiseau {i} saute de {jump:F2} m entre t = {t - 1 / 120d:F3} et {t:F3} s");
                    }
                (last, now) = (now, last);
                lastCount = count;
            }
            Console.WriteLine($"    second passage à {second:F0} s : plus grand écart sur 1/120 s : {worst:F3} m");
        }
    }

    private static bool Same(BirdPose a, BirdPose b) =>
        BitConverter.SingleToInt32Bits(a.PositionMeters.X) == BitConverter.SingleToInt32Bits(b.PositionMeters.X)
        && BitConverter.SingleToInt32Bits(a.PositionMeters.Y) == BitConverter.SingleToInt32Bits(b.PositionMeters.Y)
        && BitConverter.SingleToInt32Bits(a.PositionMeters.Z) == BitConverter.SingleToInt32Bits(b.PositionMeters.Z)
        && BitConverter.SingleToInt32Bits(a.YawRad) == BitConverter.SingleToInt32Bits(b.YawRad)
        && BitConverter.SingleToInt32Bits(a.PitchRad) == BitConverter.SingleToInt32Bits(b.PitchRad)
        && BitConverter.SingleToInt32Bits(a.RollRad) == BitConverter.SingleToInt32Bits(b.RollRad)
        && BitConverter.SingleToInt32Bits(a.Scale) == BitConverter.SingleToInt32Bits(b.Scale)
        && BitConverter.SingleToInt32Bits(a.FlapPhase01) == BitConverter.SingleToInt32Bits(b.FlapPhase01)
        && BitConverter.SingleToInt32Bits(a.FlapAmplitude01) == BitConverter.SingleToInt32Bits(b.FlapAmplitude01)
        && BitConverter.SingleToInt32Bits(a.Head01) == BitConverter.SingleToInt32Bits(b.Head01)
        && a.Species == b.Species && a.Mesh == b.Mesh;

    public static void Determinisme()
    {
        BirdWorldDefinition definition = Definition(4, 12, true, 100f, new SoarArea(Vulture, new(200f, 300f, 0f), 150f, 5));
        BirdWorld a = NewWorld(definition), b = NewWorld(definition);
        CarAt car = (t, i) => Pass(0f, Math.Floor(t / 40) * 40)(t, i);
        BirdPose[] pa = new BirdPose[256], pb = new BirdPose[256], extra = new BirdPose[256];
        WildlifeTrafficSample sa = default, sb = default;
        int compared = 0;
        for (int tick = 0; tick * Dt < 120; tick++)
        {
            StepOnce(a, ref sa, tick, 1, car, 0f, default);
            StepOnce(b, ref sb, tick, 1, car, 0f, default);
            double t = tick * Dt;
            // Un autre point de vue et d'autres temps sur le monde A : aucun effet sur les poses suivantes.
            a.Evaluate(t + .3, new Vector3(-250f, 120f, 5f), extra);
            a.Evaluate(t, new Vector3(2000f, 0f, 0f), extra);
            int na = a.Evaluate(t, Viewer, pa), nb = b.Evaluate(t, Viewer, pb);
            Require(na == nb && na > 0, $"déterminisme : {na} poses contre {nb} à t = {t:F2} s");
            for (int i = 0; i < na; i++)
            {
                Require(Same(pa[i], pb[i]), $"déterminisme : pose {i} différente à t = {t:F2} s");
                compared++;
            }
        }
        for (int g = 0; g < 4; g++)
            Require(a.State(g) == b.State(g) && a.FlushCount(g) == b.FlushCount(g) && a.Habituation(g).Equals(b.Habituation(g)), $"déterminisme : état du groupe {g} différent");
        Require(a.FlushCount(0) >= 2, $"le passage répété n'a produit que {a.FlushCount(0)} envols");
        Console.WriteLine($"    {compared} poses identiques au bit, {a.FlushCount(0)} envols du groupe 0");
    }

    public static void DensiteEtPluie()
    {
        BirdWorldDefinition definition = Definition(4, 12, false, 100f, new SoarArea(Vulture, new(200f, 300f, 0f), 150f, 5));
        Vector3 viewer = new(150f, 0f, 1.5f);
        void Count(HostBirdDensity density, float rain, out int ground, out int soar, out int[] perGroup)
        {
            BirdWorld world = NewWorld(definition, density, rain);
            WildlifeTrafficSample sample = default;
            StepOnce(world, ref sample, 0, 0, (_, _) => default, rain, default);
            BirdPose[] poses = new BirdPose[512];
            int n = world.Evaluate(0, viewer, poses);
            ground = poses.Take(n).Count(p => p.Species == Ibis);
            soar = poses.Take(n).Count(p => p.Species == Vulture);
            perGroup = [.. Enumerable.Range(0, 4).Select(g => poses.Take(n).Count(p => p.Species == Ibis && MathF.Abs(p.PositionMeters.X - g * 100f) < 20f))];
        }
        Count(HostBirdDensity.Normal, 0f, out int ground, out int soar, out _);
        Require(ground == 48 && soar == 5, $"densité normale : {ground} oiseaux posés et {soar} planeurs (attendu 48 et 5)");
        Count(HostBirdDensity.Few, 0f, out ground, out soar, out int[] perGroup);
        Require(ground == 24 && soar == 3 && perGroup[1] == 0 && perGroup[3] == 0 && perGroup[0] == 12 && perGroup[2] == 12,
            $"densité Few : {ground} posés ({string.Join("/", perGroup)} par groupe) et {soar} planeurs (attendu groupes pairs seuls : 24 et 3)");
        Count(HostBirdDensity.Normal, 90f, out ground, out soar, out perGroup);
        Require(soar == 0, $"pluie à 90 % : {soar} planeurs (attendu 0)");
        Require(perGroup.All(c => c is >= 3 and <= 4), $"pluie à 90 % : {string.Join("/", perGroup)} oiseaux par groupe (attendu 30 % de 12, soit 3 ou 4)");
        Count(HostBirdDensity.Normal, 20f, out ground, out soar, out _);
        Require(ground == 48 && soar == 5, $"pluie à 20 % : {ground} posés et {soar} planeurs (attendu aucun abri : 48 et 5)");
        Count(HostBirdDensity.None, 0f, out ground, out soar, out _);
        Require(ground == 0 && soar == 0, $"densité None : {ground + soar} oiseaux (attendu 0)");
    }

    public static void VolPlane()
    {
        SoarArea area = new(Vulture, new(200f, 300f, 0f), 150f, 5);
        BirdWorld world = NewWorld(Definition(1, 12, false, 100f, area));
        WildlifeTrafficSample sample = default;
        BirdPose[] poses = new BirdPose[64];
        float rMin = float.MaxValue, rMax = 0f;
        for (int k = 0; k < 400; k++)
        {
            double t = k * .37;
            StepOnce(world, ref sample, k, 1, Pass(-100f), 0f, default);
            int n = world.Evaluate(t, Viewer, poses);
            int soar = 0;
            for (int i = 0; i < n; i++)
            {
                BirdPose p = poses[i];
                if (p.Species != Vulture) continue;
                soar++;
                float r = MathF.Sqrt(MathF.Pow(p.PositionMeters.X - 200f, 2) + MathF.Pow(p.PositionMeters.Y - 300f, 2));
                rMin = MathF.Min(rMin, r);
                rMax = MathF.Max(rMax, r);
                Require(p.Mesh == 1, $"planeur {i} posé à t = {t:F1} s");
                Require(p.PositionMeters.Z >= 90f - 11.5f && p.PositionMeters.Z <= 90f + 11.5f, $"planeur {i} à z = {p.PositionMeters.Z:F1} m (attendu 90 ± 11 m)");
            }
            Require(soar == 5, $"{soar} planeurs à t = {t:F1} s (attendu 5)");
        }
        Console.WriteLine($"    rayons de vol plané : de {rMin:F0} à {rMax:F0} m (zone de 150 m)");
        Require(rMin >= 150f * .6f - 1f && rMax <= 150f * 1.3f + 1f, $"rayons {rMin:F0} à {rMax:F0} m hors de [90 ; 195] m");
    }

    /// <summary>20 groupes de 15 oiseaux, 32 voitures qui bouclent sur 2 400 m : de quoi envoler et reposer des groupes en permanence.</summary>
    private static (BirdWorld World, CarAt Car, BirdPose[] Poses) Crowd()
    {
        BirdWorld world = NewWorld(Definition(20, 15, true, 100f));
        CarAt car = (t, i) => new WildlifeCar(new(-200f + (float)((t * Speed + i * 75.0) % 2400.0), -3f * (i % 5), 0f), new(Speed, 0f, 0f));
        return (world, car, new BirdPose[512]);
    }

    public static void Allocation()
    {
        (BirdWorld world, CarAt car, BirdPose[] poses) = Crowd();
        WildlifeTrafficSample sample = default;
        int tick = 0, shown = 0;
        for (; tick < 600; tick++) // échauffement : JIT, premiers envols
        {
            StepOnce(world, ref sample, tick, 32, car, 0f, default);
            shown += world.Evaluate(tick * Dt, Viewer, poses);
        }
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int k = 0; k < 4000; k++, tick++)
        {
            StepOnce(world, ref sample, tick, 32, car, 0f, default);
            shown += world.Evaluate(tick * Dt + .01, new Vector3(500f + k * .1f, 0f, 1.5f), poses);
        }
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        int flushes = Enumerable.Range(0, 20).Sum(world.FlushCount);
        Console.WriteLine($"    {bytes} octets sur 4 000 Step + Evaluate, {flushes} envols, {shown} poses écrites");
        Require(shown > 0 && flushes > 0, $"rien n'a été produit ({shown} poses, {flushes} envols)");
        Require(bytes == 0, $"Step et Evaluate allouent {bytes} octets (attendu 0)");
    }

    /// <summary>Banc : 1 pas + 1 évaluation par image, 300 oiseaux, 32 voitures ; AVERT au-delà de 0,2 ms.</summary>
    public static void Cost()
    {
        (BirdWorld world, CarAt car, BirdPose[] poses) = Crowd();
        WildlifeTrafficSample sample = default;
        int tick = 0, shown = 0;
        double Window(int images)
        {
            long start = Stopwatch.GetTimestamp();
            for (int k = 0; k < images; k++, tick++)
            {
                StepOnce(world, ref sample, tick, 32, car, 0f, default);
                shown += world.Evaluate(tick * Dt, Viewer, poses);
            }
            return Stopwatch.GetElapsedTime(start).TotalMilliseconds / images;
        }
        Window(2000);
        double best = double.MaxValue;
        for (int w = 0; w < 5; w++) best = Math.Min(best, Window(4000));
        Console.WriteLine($"  ~ oiseaux : {best * 1000:F1} µs par image (1 Step + 1 Evaluate, 300 oiseaux, 32 voitures)");
        Require(shown > 0, "aucune pose produite");
        if (best > .2) throw new BenchThresholdException($"coût {best:F3} ms par image au-delà de 0,2 ms");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
