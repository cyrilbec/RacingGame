using System.Numerics;
using RacingGame.Frontend;
using RacingGame.Host.Features;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using Xunit;

namespace RacingGame.Host.Tests;

/// <summary>Plan 137, prompt 07 : trace, fichier et lecture du fantôme du meilleur tour.</summary>
[Collection("Allocations")]
public sealed class GhostLapTests : IDisposable
{
    private const float Dt = 1f / 60f;
    private static readonly EngineCoordinates Coordinates = new(EngineAxes.Godot);
    private readonly string _directory = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-ghost-"));

    public GhostLapTests() => Directory.CreateDirectory(_directory);

    public void Dispose()
    {
        try { Directory.Delete(_directory, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private GhostLap Create(string vehicleSha = "v", string stageSha = "s", Action<string>? log = null) =>
        new(_directory, "car", "stage", vehicleSha, stageSha, log);

    private static PublishedStep Step(long attempt, long tick, double elapsed, float x, bool finished = false, double? best = null) =>
        new(attempt, tick, tick / 1000d, new VehicleFrame(new VehicleState(new Vector3(x, 0, 0), Quaternion.Identity, Vector3.Zero, Vector3.Zero, 0f, 1)),
            new StageStatus(!finished, finished, 0, 0, elapsed, best, 0f));

    /// <summary>Un tour à 10 m/s, un échantillon tous les 1/60 s.</summary>
    private static void Drive(GhostLap ghost, long attempt, double seconds, bool finish = true)
    {
        long tick = 0;
        for (double t = 0; t <= seconds; t += Dt)
        {
            PublishedStep step = Step(attempt, ++tick, t, (float)(t * 10d));
            ghost.Step(in step, in step, 0f, Dt, Coordinates);
        }
        if (finish)
        {
            PublishedStep done = Step(attempt, ++tick, seconds, (float)(seconds * 10d), finished: true, best: seconds);
            ghost.Step(in done, in done, 0f, Dt, Coordinates);
        }
    }

    [Fact(DisplayName = "fantôme : aller-retour du fichier")]
    public async Task Aller_retour_du_fichier()
    {
        GhostLap ghost = Create();
        Drive(ghost, 1, 3.0);
        await ghost.PendingWrite;
        Assert.True(File.Exists(ghost.FilePath));
        Assert.True(ghost.HasBest);

        GhostLap loaded = Create();
        Assert.True(loaded.HasBest);
        Assert.Equal(ghost.BestCount, loaded.BestCount);
        Assert.Equal(3.0, loaded.BestSeconds, 6);
        Assert.True(ghost.Best.SequenceEqual(loaded.Best, new SampleComparer()));
    }

    [Fact(DisplayName = "fantôme : fichier d'une autre empreinte ou tronqué refusé")]
    public async Task Autre_empreinte_ou_fichier_tronque_refuse()
    {
        GhostLap ghost = Create();
        Drive(ghost, 1, 2.0);
        await ghost.PendingWrite;

        List<string> log = [];
        GhostLap other = Create(vehicleSha: "autre", log: log.Add);
        Assert.False(other.HasBest);
        Assert.Single(log);

        byte[] bytes = File.ReadAllBytes(ghost.FilePath);
        File.WriteAllBytes(ghost.FilePath, bytes[..^7]);
        log.Clear();
        Assert.False(Create(log: log.Add).HasBest);
        Assert.Single(log);
    }

    [Fact(DisplayName = "fantôme : un tour plus lent ne remplace pas le meilleur")]
    public async Task Tour_plus_lent_ignore()
    {
        GhostLap ghost = Create();
        Drive(ghost, 1, 2.0);
        await ghost.PendingWrite;
        int count = ghost.BestCount;
        long length = new FileInfo(ghost.FilePath).Length;

        Drive(ghost, 2, 3.0);
        await ghost.PendingWrite;
        Assert.Equal(2.0, ghost.BestSeconds, 6);
        Assert.Equal(count, ghost.BestCount);
        Assert.Equal(length, new FileInfo(ghost.FilePath).Length);

        Drive(ghost, 3, 1.5);
        await ghost.PendingWrite;
        Assert.Equal(1.5, ghost.BestSeconds, 6);
        Assert.True(Create().BestSeconds < 1.51);
    }

    [Fact(DisplayName = "fantôme : interpolation entre deux échantillons")]
    public void Interpolation_entre_deux_echantillons()
    {
        GhostLap ghost = Create();
        ghost.SetBest([new GhostSample { T = 0f, Orientation = Quaternion.Identity }, new GhostSample { T = Dt, Position = new Vector3(1, 0, 0), Orientation = Quaternion.Identity }], 1d);
        PublishedStep step = Step(1, 1, 1d / 120d, 0f);
        ghost.Step(in step, in step, 0f, Dt, Coordinates);
        Assert.True(ghost.Visible);
        Vector3 expected = Coordinates.Position(new Vector3(0.5f, 0, 0));
        Assert.True(Vector3.Distance(expected, ghost.Pose.Body.Position) < 1e-6f, $"{ghost.Pose.Body.Position} au lieu de {expected}");
    }

    [Fact(DisplayName = "fantôme : masqué avant le départ et après l'arrivée")]
    public void Masque_hors_du_tour()
    {
        GhostLap ghost = Create();
        ghost.SetBest([new GhostSample { T = 0f, Orientation = Quaternion.Identity }, new GhostSample { T = 1f, Position = new Vector3(10, 0, 0), Orientation = Quaternion.Identity }], 1d);
        PublishedStep before = Step(1, 1, 0d, 0f) with { Stage = new StageStatus(false, false, 0, 0, 0d, null, 0f) };
        ghost.Step(in before, in before, 0f, Dt, Coordinates);
        Assert.False(ghost.Visible);
        PublishedStep late = Step(1, 2, 2d, 0f);
        ghost.Step(in late, in late, 0f, Dt, Coordinates);
        Assert.False(ghost.Visible);
    }

    [Fact(DisplayName = "fantôme : aucune allocation par Tick en lecture")]
    public void Aucune_allocation_en_lecture()
    {
        GhostLap ghost = Create();
        GhostSample[] best = new GhostSample[600];
        for (int i = 0; i < best.Length; i++) best[i] = new GhostSample { T = i * Dt, Position = new Vector3(i, 0, 0), Orientation = Quaternion.Identity };
        ghost.SetBest(best, 10d);
        long tick = 0;
        for (int i = 0; i < 50; i++) { PublishedStep warm = Step(1, ++tick, i * 0.005, 0f); ghost.Step(in warm, in warm, 0.5f, Dt, Coordinates); }
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 50; i < 1500; i++)
        {
            PublishedStep step = Step(1, ++tick, i * 0.005, 0f);
            ghost.Step(in step, in step, 0.5f, Dt, Coordinates);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(ghost.Visible);
        Assert.True(allocated == 0, $"Step a alloué {allocated} octets (attendu 0)");
    }

    private sealed class SampleComparer : IEqualityComparer<GhostSample>
    {
        public bool Equals(GhostSample a, GhostSample b) => a.T == b.T && a.Position == b.Position && a.Orientation == b.Orientation &&
            a.WheelSteerRad == b.WheelSteerRad && a.SuspensionMeters == b.SuspensionMeters && a.WheelSpeedsRadPerSec == b.WheelSpeedsRadPerSec;
        public int GetHashCode(GhostSample s) => s.T.GetHashCode();
    }
}
