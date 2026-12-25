using System.Text.Json;
using RacingGame.AI.Limit;
using RacingGame.Harness;
using Xunit;

namespace RacingGame.AI.Tests;

/// <summary>Avancement d'un calcul montré par <c>tools/ai_learning</c>.</summary>
public sealed class AiLimitLiveTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("rg-direct-").FullName;
    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private JsonElement Read()
    {
        using JsonDocument json = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(_directory, AiLimitLive.FileName)));
        return json.RootElement.Clone();
    }

    [Fact(DisplayName = "Avancement : une voiture finie ou perdue garde sa dernière place, et la part faite avance avec les voitures")]
    public void Cars_and_share()
    {
        AiLimitLive live = new(_directory);
        live.Begin("Affinage fin", 4, .5, 1, [new(null, 4), new("Pluie", 4)], generation: 1, generations: 2);
        Assert.Equal((.75, .75, "attend"), (Read().GetProperty("fraction").GetDouble(), Read().GetProperty("startFraction").GetDouble(), Read().GetProperty("cars")[0].GetProperty("state").GetString()));
        live.Sample(new LimitLiveSample(0, LimitLiveState.Running, 2, new LimitTracePoint(1.5f, -2f, 30f)));
        live.Sample(new LimitLiveSample(0, LimitLiveState.Lost, 0, default));
        JsonElement read = Read(), car = read.GetProperty("cars")[0];
        Assert.Equal(("perdue", 2, 150, -200), (car.GetProperty("state").GetString(), car.GetProperty("lap").GetInt32(), car.GetProperty("x").GetInt32(), car.GetProperty("y").GetInt32()));
        Assert.Equal(.875, read.GetProperty("fraction").GetDouble(), 6);
        Assert.Equal("Affinage fin, génération 2 sur 2", read.GetProperty("activity").GetString());
    }

    [Fact(DisplayName = "Avancement : une étape refaite ne le fait pas reculer, la fin d'un couple le termine")]
    public void Share_never_goes_back()
    {
        AiLimitLive live = new(_directory);
        live.Begin("Validation", 5, .95, 1, [new("Sec", 11)]);
        live.Begin("Affinage fin", 4, .62, .95, [new(null, 4)], 0, 20);
        Assert.Equal(.95, Read().GetProperty("fraction").GetDouble(), 6);
        live.End(finished: true);
        Assert.Equal((1d, 0), (Read().GetProperty("fraction").GetDouble(), Read().GetProperty("cars").GetArrayLength()));
    }

    [Fact(DisplayName = "Avancement : un lecteur qui tient le fichier ne gêne ni le calcul ni l'écriture suivante")]
    public void Reader_never_blocks()
    {
        AiLimitLive live = new(_directory);
        live.Begin("Validation", 5, 0, 1, [new("Sec", 11)]);
        using (new FileStream(Path.Combine(_directory, AiLimitLive.FileName), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) live.Begin("Suite", 5, 0, 1, []);
        Assert.Equal("Suite", Read().GetProperty("activity").GetString());
        using (new FileStream(Path.Combine(_directory, AiLimitLive.FileName), FileMode.Open, FileAccess.Read, FileShare.None)) live.Begin("Refusée", 5, 0, 1, []);
        Assert.Equal("Suite", Read().GetProperty("activity").GetString());
    }
}
