using System.Numerics;
using System.Runtime.InteropServices;
using RacingGame.Frontend;
using RacingGame.Frontend.Wildlife;
using RacingGame.Host;
using RacingGame.Host.Wildlife;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Presentation;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session;
using RacingGame.Session.Hosting;

namespace RacingGame.Host.Tests;

/// <summary>Oiseaux dans l'hôte (plan 64, prompt 10) : publication, <c>Lod</c>, désactivation totale, rejeu à toute cadence, vent.</summary>
internal static class OiseauxHoteScenarios
{
    private const string VehicleId = "2024_porsche_992_gt3_r";
    private const float Speed = 55f;
    private static readonly EngineCoordinates Godot = new(EngineAxes.Godot);

    private static readonly BirdSpecies[] Species =
    [
        new("white_ibis", BirdKind.Ground, 1.4f, 18f, 15f, 11f, 12f, .5f, 25f, 45f, 3.5f, .2f, 60f, .95f, .60f),
        new("turkey_vulture", BirdKind.Soar, 0f, 0f, 0f, 11f, 90f, 0f, 0f, 0f, 1.5f, .9f, 30f, 1.70f, .70f),
    ];

    private static BirdWorldDefinition Definition(bool soar)
    {
        BirdSpot[] spots = [.. Enumerable.Range(0, 8).Select(i => new BirdSpot(new Vector3(MathF.Cos(i) * 2f, 15f + MathF.Sin(i) * 2f, 0f), i * .5f))];
        return new(Species, [new BirdGroup("g0", 0, new BirdSite(spots))], soar ? [new SoarArea(1, new(0f, 15f, 0f), 100f, 2)] : [], 99);
    }

    /// <summary>Un publieur seul, sans hôte : la file reçoit une voiture à 55 m/s le long de +X (envol vers x = -70 m).</summary>
    private sealed class Rig
    {
        public readonly WildlifeTrafficQueue Queue = new(4096);
        public readonly HostBuffers Buffers = new(1, 0, 0, birdCapacity: HostBufferLimits.BirdCapacity);
        public readonly BirdWorld World;
        public readonly BirdPublisher Publisher;
        public FrameView View = new();
        private long _enqueued = -1;

        public Rig(BirdWorldDefinition definition, WeatherTimeline? timeline, WindSettings? wind, Vector3 camera, Func<Vector3?>? viewer = null)
        {
            World = new(definition, HostBirdDensity.Normal);
            Publisher = new BirdPublisher(World, definition, Queue, Buffers, () => new WeatherSources(timeline, false, null, null, 0f, null, wind), viewer);
            Publisher.Reset();
            View.Camera.Pose.Position = Godot.Position(camera);
        }

        /// <summary>Remplit la file jusqu'à <paramref name="seconds"/> + 0,2 s (la simulation est en avance sur l'image), puis publie l'image.</summary>
        public void Frame(double seconds, double previous)
        {
            for (long tick = _enqueued + 1; tick * .05 <= seconds + .2; tick++)
            {
                double t = tick * .05;
                WildlifeTrafficSample sample = default;
                sample.Attempt = 1;
                sample.Tick = tick;
                sample.TimeSeconds = t;
                sample.CarCount = 1;
                sample.Cars[0] = t < 12 ? new WildlifeCar(new(-300f + Speed * (float)t, 0f, 0f), new(Speed, 0f, 0f)) : new WildlifeCar(new(-5000f, 5000f, 0f), Vector3.Zero);
                Queue.TryEnqueue(in sample);
                _enqueued = tick;
            }
            PublishedStep before = new(1, 0, previous, default, default), after = new(1, 0, seconds, default, default);
            FrameContext context = new(in before, in after, 1f, seconds - previous, Godot, false, 1f, ref View);
            Publisher.Publish(in context, ref View);
        }
    }

    public static void Hote()
    {
        BirdWorldDefinition definition = Definition(soar: true);
        // Caméra à 20 m des oiseaux : Lod 0 ; à 100 m : Lod 1 ; à 400 m : seuls les rapaces (portée 1 500 m).
        foreach ((float y, int ground, byte lod) in new (float, int, byte)[] { (-5f, 8, 0), (-85f, 8, 1), (-385f, 0, 1) })
        {
            Rig rig = new(definition, null, null, new Vector3(0f, y, 1.5f));
            rig.Frame(0, 0);
            ReadOnlySpan<BirdInstanceView> birds = rig.Buffers.Birds;
            int walkers = 0;
            foreach (BirdInstanceView b in birds)
            {
                if (b.Species == 0) { walkers++; Require(b.Lod == lod, $"caméra y = {y} : Lod {b.Lod} (attendu {lod})"); Require(b.Mesh == 0, "oiseau au sol publié en vol"); }
                else Require(b.Mesh == 1, "rapace publié posé");
            }
            Require(walkers == ground, $"caméra y = {y} : {walkers} oiseaux au sol (attendu {ground})");
            Require(rig.View.BirdCount == (uint)birds.Length && birds.Length == walkers + 2, $"BirdCount {rig.View.BirdCount} pour {birds.Length} publiés ({walkers} au sol + 2 rapaces)");
        }
        // Caméra réellement affichée (pose d'écouteur du moteur, p. ex. caméra de capture hors de la voiture) : elle décide des portées, pas la caméra de jeu.
        foreach ((float game, float shown, int ground, byte lod) in new (float, float, int, byte)[] { (-385f, -5f, 8, 0), (-5f, -385f, 0, 1) })
        {
            Vector3 viewer = new(0f, shown, 1.5f);
            Rig rig = new(definition, null, null, new Vector3(0f, game, 1.5f), () => viewer);
            rig.Frame(0, 0);
            int walkers = 0;
            foreach (BirdInstanceView b in rig.Buffers.Birds)
                if (b.Species == 0) { walkers++; Require(b.Lod == lod, $"caméra de jeu y = {game}, affichée y = {shown} : Lod {b.Lod} (attendu {lod})"); }
            Require(walkers == ground, $"caméra de jeu y = {game}, affichée y = {shown} : {walkers} oiseaux au sol (attendu {ground}) : la portée suit la caméra affichée");
        }
        Rig steady = new(definition, null, null, new Vector3(0f, -85f, 1.5f));
        double time = 0;
        for (int i = 0; i < 120; i++) { steady.Frame(time + 1d / 60d, time); time += 1d / 60d; }
        long allocated = 0;
        for (int i = 0; i < 1000; i++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            steady.Frame(time + 1d / 60d, time);
            allocated += GC.GetAllocatedBytesForCurrentThread() - before;
            time += 1d / 60d;
        }
        // La file se vide au rythme de l'image : sa propre préparation n'est pas dans la mesure, seul Publish l'est.
        Require(steady.View.BirdCount > 0, "aucun oiseau publié en régime établi");
        Console.WriteLine($"    {steady.View.BirdCount} oiseaux publiés à t = {time:F1} s, {allocated} octets sur 1 000 images (Rig compris)");
        PublishAllocation(definition);

        // Hôte réel : Sebring publie ses oiseaux, le tampon et la vue concordent.
        using HostRun run = new("sebring", null);
        Require(run.Host.Info.StageScene!.Birds.Species.Count == 4, $"{run.Host.Info.StageScene!.Birds.Species.Count} espèces décrites pour Sebring (attendu 4)");
        for (int i = 0; i < 130; i++) run.Frame();
        long total = 0;
        uint seen = 0;
        for (int i = 0; i < 300; i++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            run.Host.Tick(1d / 60d, ref run.View);
            total += GC.GetAllocatedBytesForCurrentThread() - before;
            run.Advance();
            seen = Math.Max(seen, run.View.BirdCount);
            Require(run.View.BirdCount == (uint)run.Host.Buffers.Birds.Length, "BirdCount différent du tampon publié");
        }
        Require(seen > 0, "Sebring : aucun oiseau publié en 300 images");
        Require(total == 0, $"Sebring : Tick a alloué {total} octets sur 300 images avec oiseaux (attendu 0)");
        Console.WriteLine($"    Sebring : jusqu'à {seen} oiseaux publiés");
    }

    private static void PublishAllocation(BirdWorldDefinition definition)
    {
        Rig rig = new(definition, null, null, new Vector3(0f, -85f, 1.5f));
        double time = 0;
        // Avance jusqu'après le passage, puis mesure Publish seul (file déjà pleine).
        for (int i = 0; i < 1200; i++) { rig.Frame(time + 1d / 60d, time); time += 1d / 60d; }
        FrameContext context = new(new(1, 0, time, default, default), new(1, 0, time, default, default), 1f, 1d / 60d, Godot, false, 1f, ref rig.View);
        for (int i = 0; i < 10; i++) rig.Publisher.Publish(in context, ref rig.View);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) rig.Publisher.Publish(in context, ref rig.View);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(allocated == 0, $"Publish a alloué {allocated} octets sur 1 000 appels (attendu 0)");
    }

    public static void Desactives()
    {
        byte[] reference, bare;
        FrameView normal, none;
        using (HostRun run = new("sebring", HostBirdDensity.Normal))
        {
            Require(run.Host.HasWildlifeTraffic && run.Host.Birds is not null, "Normal : file et publieur attendus");
            for (int i = 0; i < 90; i++) run.Frame();
            normal = run.View;
        }
        using (HostRun run = new("sebring", HostBirdDensity.None))
        {
            Require(!run.Host.HasWildlifeTraffic, "None : la file de prélèvement doit être nulle");
            Require(run.Host.Birds is null, "None : aucun publieur d'oiseaux");
            Require(run.Host.Info.StageScene!.Birds.Species.Count == 0, "None : la liste d'espèces doit être vide");
            for (int i = 0; i < 90; i++) { run.Frame(); Require(run.View.BirdCount == 0 && run.Host.Buffers.Birds.Length == 0, "None : aucun oiseau publié"); }
            none = run.View;
        }
        // Les oiseaux n'écrivent que BirdCount : le reste de la vue est identique au bit.
        // Scatter (Revision, ChunkCount) suit la file de gomme de la session, donc la charge : hors du périmètre des oiseaux.
        normal.BirdCount = 0;
        normal.Scatter.Revision = none.Scatter.Revision = 0;
        normal.Scatter.ChunkCount = none.Scatter.ChunkCount = 0;
        // Le planning de rafraîchissement compte les images publiées : même hors du périmètre des oiseaux.
        normal.RenderSchedule = none.RenderSchedule = default;
        reference = MemoryMarshal.AsBytes(new Span<FrameView>(ref normal)).ToArray();
        bare = MemoryMarshal.AsBytes(new Span<FrameView>(ref none)).ToArray();
        Require(reference.AsSpan().SequenceEqual(bare), "None : la vue diffère de celle avec oiseaux hors BirdCount");
    }

    /// <summary>Les cinq circuits : chargement, espèces de la recette, modèles présents, publication en jeu.</summary>
    public static void Circuits()
    {
        // Recette de chaque circuit (contrat-donnees.md ; Long Beach : perchoirs de grackles sur les palmiers, prompt 15).
        (string Stage, string[] Species)[] expected =
        [
            ("sebring", ["white_ibis", "cattle_egret", "grackle", "turkey_vulture"]),
            ("long_beach", ["grackle"]),
            ("road_atlanta", ["american_crow", "starling", "red_tailed_hawk", "turkey_vulture"]),
            ("daytona", ["western_gull", "white_ibis", "grackle", "turkey_vulture"]),
        ];
        string content = Path.Combine(Path.GetDirectoryName(GameHostScenarios.FindClientRoot())!, "content");
        foreach ((string stage, string[] species) in expected)
        {
            using HostRun run = new(stage, HostBirdDensity.Normal);
            Require(run.Host.HasWildlifeTraffic && run.Host.Birds is not null, $"{stage} : file et publieur attendus");
            IReadOnlyList<BirdSpeciesInfo> described = run.Host.Info.StageScene!.Birds.Species;
            Require(described.Select(x => x.Id).Order().SequenceEqual(species.Order()), $"{stage} : espèces {string.Join(",", described.Select(x => x.Id))} (attendu {string.Join(",", species)})");
            foreach (BirdSpeciesInfo info in described)
            {
                Require(File.Exists(Path.Combine(content, info.Model)), $"{stage} : modèle absent {info.Model}");
                Require(File.Exists(Path.Combine(content, Path.GetDirectoryName(info.Model)!, "rig.json")), $"{stage} : rig.json absent pour {info.Id}");
            }
            uint seen = 0;
            for (int i = 0; i < 300; i++)
            {
                run.Frame();
                seen = Math.Max(seen, run.View.BirdCount);
                Require(run.View.BirdCount == (uint)run.Host.Buffers.Birds.Length, $"{stage} : BirdCount différent du tampon publié");
            }
            Require(seen > 0, $"{stage} : aucun oiseau publié en 300 images");
            Console.WriteLine($"    {stage} : {described.Count} espèces, jusqu'à {seen} oiseaux publiés");
        }
    }

    /// <summary>Même circuit de voiture, trois cadences d'image : mêmes envols aux mêmes instants simulés.</summary>
    public static void Rejeu()
    {
        BirdWorldDefinition definition = Definition(soar: false);
        int[] rates = [30, 60, 144];
        List<int[]> series = [];
        List<BirdInstanceView[]> ends = [];
        foreach (int rate in rates)
        {
            Rig rig = new(definition, null, null, new Vector3(0f, -85f, 1.5f));
            List<int> flushes = [];
            double previous = 0;
            for (int frame = 0; frame <= 14 * rate; frame++)
            {
                double t = frame / (double)rate;
                rig.Frame(t, previous);
                previous = t;
                if (frame % (rate / 2) == 0) flushes.Add(rig.World.FlushCount(0));
            }
            series.Add([.. flushes]);
            ends.Add(rig.Buffers.Birds.ToArray());
        }
        Require(series[0].Max() > 0, "aucun envol sur le passage");
        for (int i = 1; i < series.Count; i++)
        {
            Require(series[i].SequenceEqual(series[0]), $"envols différents à {rates[i]} Hz : {string.Join(",", series[i])} contre {string.Join(",", series[0])} à {rates[0]} Hz");
            Require(ends[i].AsSpan().SequenceEqual(ends[0]), $"poses finales différentes à {rates[i]} Hz");
        }
        Console.WriteLine($"    envols par demi-seconde : {string.Join(",", series[0])} (identiques à {string.Join(", ", rates)} Hz)");
    }

    /// <summary>Le vent de la météo atteint <c>Step</c> : les oiseaux fuient autrement qu'en air calme.</summary>
    public static void Vent()
    {
        WeatherTimeline timeline = new([new WeatherKey(0, 0f, .2f, 20f)]);
        WindSettings wind = new(WindMode.Strong, 0f, 7, true);
        Vector3 mean = new WindModel(timeline, wind).Evaluate(3d).VelocityMps;
        Require(mean.Length() > 3f, $"vent de test trop faible ({mean.Length():F1} m/s)");
        float calm = MeanDisplacement(null, null, mean), blown = MeanDisplacement(timeline, wind, mean);
        Console.WriteLine($"    déplacement moyen le long du vent à t = 10 s : {calm:F1} m (calme), {blown:F1} m (vent {mean.Length():F1} m/s)");
        Require(blown < calm - 3f, $"vent non transmis à Step : {blown:F2} m avec vent contre {calm:F2} m sans");

        static float MeanDisplacement(WeatherTimeline? timeline, WindSettings? wind, Vector3 direction)
        {
            Rig rig = new(Definition(soar: false), timeline, wind, new Vector3(0f, -85f, 1.5f));
            double previous = 0;
            for (int frame = 0; frame <= 10 * 60; frame++) { double t = frame / 60d; rig.Frame(t, previous); previous = t; }
            Vector3 axis = Vector3.Normalize(new Vector3(direction.X, direction.Y, 0f));
            float sum = 0;
            ReadOnlySpan<BirdInstanceView> birds = rig.Buffers.Birds;
            Require(birds.Length == 8, $"{birds.Length} oiseaux publiés (attendu 8)");
            foreach (BirdInstanceView b in birds)
            {
                Vector3 iso = new(-b.Position.Z, -b.Position.X, b.Position.Y);
                sum += Vector3.Dot(iso - new Vector3(0f, 15f, 0f), axis);
            }
            return sum / birds.Length;
        }
    }

    /// <summary>Hôte réel sur un circuit, à pas virtuel : une image par appel de <see cref="Frame"/>.</summary>
    private sealed class HostRun : IDisposable
    {
        private readonly SteppedHost _pace = new();
        private readonly string _userData = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-oiseaux-"));
        public readonly GameHost Host;
        public FrameView View;

        public HostRun(string stageId, HostBirdDensity? density)
        {
            Directory.CreateDirectory(_userData);
            string root = GameHostScenarios.FindClientRoot();
            Host = GameHost.Create(new HostOptions
            {
                LoopOptions = _pace.LoopOptions,
                Content = new DirectoryHostContent(root, _userData, HostEngine.Godot),
                VehicleId = VehicleId,
                StageId = stageId,
                DriverOverride = new ScriptedDriver(Enumerable.Repeat(new DriverInputs { RequestedGear = 1, Throttle = .5f }, 20_000)),
                Birds = density,
                Log = (level, message) => { if (level == HostLogLevel.Error) Console.Error.WriteLine("host : " + message); },
            });
            _pace.Start(Host);
            for (int i = 0; i < 5; i++) Frame();
        }

        public void Frame() => _pace.Image(1d / 60d, ref View);

        public void Advance() => _pace.Advance(1d / 60d);

        public void Dispose()
        {
            Host.Dispose();
            _pace.Dispose();
            try { Directory.Delete(_userData, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
