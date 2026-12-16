using RacingGame.Physics;
using System.Text.Json;
using RacingGame.Physics.Track;
using RacingGame.Session;

public static class TireBarrierCoverageScenarios
{
    /// <summary>Aucun circuit ne publie de barrière que le jeu rejette au chargement.</summary>
    public static void NoRejectedEntry(string stagesDirectory)
    {
        List<string> rejected = [];
        foreach (string stage in new[] { "sebring", "daytona", "long_beach", "road_atlanta" })
        {
            Stream Open(string file) => File.OpenRead(Path.Combine(stagesDirectory, stage, file));
            using Stream source = Open("obstacles.json");
            StageSolid[] originals = JsonSerializer.Deserialize(source, SessionJsonContext.Stage.StageSolidArray)!;
            TireBarrierManifest.Result loaded = TireBarrierManifest.Load(Open, originals);
            Console.WriteLine($"  {stage} : {loaded.Barriers.Length} barrières chargées, {loaded.Diagnostics.Length} rejets");
            rejected.AddRange(loaded.Diagnostics.Select(d => $"{stage} : {d}"));
        }
        if (rejected.Count > 0) throw new InvalidOperationException(string.Join("; ", rejected.Take(5)));
    }

    /// <summary>Sortie du dernier virage de Sebring (5 270 à 5 670 m) : les piles de pneus y sont déformables et chargées sans rejet.</summary>
    public static void SebringLastTurn(string stageDirectory)
    {
        Stream Open(string file) => File.OpenRead(Path.Combine(stageDirectory, file));
        using Stream source = Open("obstacles.json");
        StageSolid[] originals = JsonSerializer.Deserialize(source, SessionJsonContext.Stage.StageSolidArray)!;
        TireBarrierManifest.Result loaded = TireBarrierManifest.Load(Open, originals);
        if (loaded.Diagnostics.Length > 0) throw new InvalidOperationException(string.Join("; ", loaded.Diagnostics.Take(5)));
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(stageDirectory, "trackside_physics.json")));
        HashSet<string> ids = loaded.Barriers.Select(b => b.Id).ToHashSet(StringComparer.Ordinal);
        int count = manifest.RootElement.GetProperty("objects").EnumerateArray().Count(o =>
            o.GetProperty("stationMeters").GetDouble() is >= 5270 and <= 5670 && ids.Contains(o.GetProperty("id").GetString()!));
        Console.WriteLine($"  barrières chargées en sortie du dernier virage : {count} (total {loaded.Barriers.Length})");
        if (count < 45) throw new InvalidOperationException($"{count} barrières chargées, 45 attendues au moins.");
    }
}
