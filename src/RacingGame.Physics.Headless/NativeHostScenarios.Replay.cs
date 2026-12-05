using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using RacingGame.Host;
using RacingGame.Host.Native;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Session.Replay;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Rejeu image par image par l'API C : le même replay est rejoué deux fois avec <c>rg_host_tick(1/60)</c>, sans attente puis avec
/// 50 ms d'attente par image (rendu hors ligne lent). Déterministe = mêmes <c>body.position</c> au bit près, image par image.
/// Tant que <c>rg_host_options</c> n'a pas de champ <c>offline_step</c>, la simulation suit l'horloge : l'écart dépend de la machine,
/// il est mesuré et affiché sans verdict. Dès que le champ existe, il est mis à 1 et l'égalité au bit près est exigée.
/// </summary>
internal static unsafe partial class NativeHostScenarios
{
    private const int ReplayRecordSeconds = 20, ReplayImagesPerSecond = 60, ReplaySlowImageMilliseconds = 50;

    private readonly record struct ReplayRun(Vector3[] Positions, long[] Ticks);

    public static void VerifyFixedStepReplay()
    {
        string clientRoot = GameHostScenarios.FindClientRoot();
        using UserScope scope = new();
        string replayPath = Path.Combine(scope.Sub("replay"), "pas-fixe.rgreplay");
        RecordScriptedReplay(clientRoot, scope.Sub("record"), replayPath);

        FieldInfo? offline = typeof(RgHostOptions).GetField("OfflineStep");
        ReplayRun fast = PlayReplay(clientRoot, scope.Sub("rapide"), replayPath, 0, offline);
        ReplayRun slow = PlayReplay(clientRoot, scope.Sub("lent"), replayPath, ReplaySlowImageMilliseconds, offline);

        float unitsPerMeter = 100f; // moteur Unreal : positions en cm
        int images = fast.Positions.Length, different = 0, first = -1, firstPublished = -1, compared = 0;
        float maxGap = 0f;
        for (int i = 0; i < images; i++)
        {
            bool published = fast.Ticks[i] > 0 && slow.Ticks[i] > 0;
            float gap = Vector3.Distance(fast.Positions[i], slow.Positions[i]) / unitsPerMeter;
            if (published) { compared++; maxGap = MathF.Max(maxGap, gap); }
            if (SameBits(fast.Positions[i], slow.Positions[i])) continue;
            different++;
            if (first < 0) first = i;
            if (published && firstPublished < 0) firstPublished = i;
        }

        string Describe(int i) => i < 0 ? "aucune" :
            $"{i + 1} (latest_tick {fast.Ticks[i]} / {slow.Ticks[i]}" +
            (fast.Ticks[i] > 0 && slow.Ticks[i] > 0
                ? $", écart {Vector3.Distance(fast.Positions[i], slow.Positions[i]) / unitsPerMeter:G4} m)" : ", image non publiée d'un côté)");

        string report = $"{different} images différentes sur {images} ; première image divergente : {Describe(first)} ; " +
            $"première divergente publiée des deux côtés : {Describe(firstPublished)} ; écart maximal {maxGap:G4} m sur {compared} images publiées ; " +
            $"dernière image : latest_tick {fast.Ticks[^1]} (0 ms) / {slow.Ticks[^1]} ({ReplaySlowImageMilliseconds} ms)";

        if (offline is null)
        {
            Console.WriteLine($"    rejeu à pas fixe (mesure, sans offline_step) : {(different == 0 ? "déterministe" : "NON déterministe")} ; {report}");
            return;
        }
        Require(different == 0, $"offline_step = 1 : positions différentes ; {report}");
        foreach (ReplayRun run in new[] { fast, slow })
            Require(Vector3.Distance(run.Positions[0], run.Positions[^1]) / unitsPerMeter > 1f, $"offline_step = 1 : le rejeu n'avance pas ; {report}");
        Console.WriteLine($"    rejeu à pas fixe (offline_step = 1) : déterministe ; {report}");
    }

    private static bool SameBits(Vector3 a, Vector3 b) =>
        BitConverter.SingleToInt32Bits(a.X) == BitConverter.SingleToInt32Bits(b.X) &&
        BitConverter.SingleToInt32Bits(a.Y) == BitConverter.SingleToInt32Bits(b.Y) &&
        BitConverter.SingleToInt32Bits(a.Z) == BitConverter.SingleToInt32Bits(b.Z);

    /// <summary>20 s de commandes scriptées (celles de « météo et rejeu ») jouées dans la session composée par l'hôte, puis enregistrées.</summary>
    private static void RecordScriptedReplay(string clientRoot, string userData, string path)
    {
        const int Hz = SimulationRate.DefaultFrequencyHz, Steps = ReplayRecordSeconds * Hz;
        ReplayRecorder recorder = new(new ScriptedDriver(WeatherReplayScenarios.Script(Steps, Hz)), Steps);
        using GameHost host = GameHost.Create(new HostOptions
        {
            Content = new DirectoryHostContent(clientRoot, userData, HostEngine.Unreal),
            VehicleId = VehicleId,
            StageId = StageId,
            DriverOverride = recorder,
        });
        host.Compose();
        PhysicsSession session = host.ComposedSession.Session;
        Require(session.Rate.FrequencyHz == Hz, $"fréquence de physique {session.Rate.FrequencyHz} Hz (attendu {Hz})");
        VehicleSpawn spawn = host.ComposedSession.Spawn;
        session.Reset(in spawn);
        for (int i = 0; i < Steps; i++) session.Advance();
        recorder.ToFile(new ReplayHeader { VehicleId = VehicleId, StageId = StageId, PhysicsHz = Hz }, in spawn).Save(path);
    }

    /// <summary>Rejoue le fichier par les exports : une image par <c>rg_host_tick(1/60)</c>, <c>body.position</c> et <c>replay.latest_tick</c> relevés.</summary>
    private static ReplayRun PlayReplay(string clientRoot, string userData, string replayPath, int sleepMilliseconds, FieldInfo? offline)
    {
        var start = (delegate* unmanaged[Cdecl]<nint, int>)&Exports.Start;
        var tick = (delegate* unmanaged[Cdecl]<nint, double, FrameView*, int>)&Exports.Tick;
        using Utf8 s = new();
        RgHostOptions o = Make(s, clientRoot, userData, VehicleId, StageId);
        o.ReplayPath = s.Of(replayPath);
        if (offline is not null)
        {
            object boxed = o;
            offline.SetValue(boxed, (byte)1);
            o = (RgHostOptions)boxed;
        }
        int code = CreateHost(&o, out nint handle);
        FrameView* view = (FrameView*)NativeMemory.AllocZeroed(1, (nuint)sizeof(FrameView));
        try
        {
            Require(code == 0 && handle != 0, $"création : {code} {LastError()}");
            Require(start(handle) == 0, $"rg_host_start : {LastError()}");
            int images = ReplayRecordSeconds * ReplayImagesPerSecond;
            ReplayRun run = new(new Vector3[images], new long[images]);
            for (int i = 0; i < images; i++)
            {
                Require(tick(handle, 1d / ReplayImagesPerSecond, view) == 0, $"rg_host_tick à l'image {i + 1} : {LastError()}");
                run.Positions[i] = view->Body.Position;
                run.Ticks[i] = view->Replay.LatestTick;
                if (sleepMilliseconds > 0) Thread.Sleep(sleepMilliseconds);
            }
            Require(view->Replay.Active == 1 && view->Health.Faulted == 0, $"rejeu actif {view->Replay.Active}, défaut {view->Health.Faulted}");
            return run;
        }
        finally
        {
            DestroyHost(handle);
            NativeMemory.Free(view);
        }
    }
}
