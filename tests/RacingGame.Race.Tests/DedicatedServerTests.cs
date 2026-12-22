using System.Net;
using RacingGame.Physics.Weather;
using RacingGame.Race.Dedicated;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Race.Tests;

/// <summary>Plan 140, prompt 06 (contrat-programmes.md, section 3) : lecture et validation de <c>server.json</c>. Le scénario complet (processus, client UDP, arrêt) est dans <c>DedicatedServerScenarioTests</c> (palier reference).</summary>
public sealed class DedicatedServerTests
{
    private static string Content => TestPaths.Content.Replace('\\', '/');

    private static bool Parse(string json, out ServerConfig config, out string error) => ServerConfig.TryParse(json, TestPaths.Repository, out config, out error);

    private static string Json(string fields) => "{ \"content\": \"" + Content + "\"" + (fields.Length > 0 ? ", " + fields : "") + " }";

    [Fact(DisplayName = "server.json : les valeurs par défaut du contrat")]
    public void Defaults()
    {
        Assert.True(Parse(Json(""), out ServerConfig config, out string error), error);
        Assert.Equal("sebring", config.Stage);
        Assert.Equal(10, config.Laps);
        Assert.Equal(14, config.Ai);
        Assert.Equal("porsche_992_gt3_cup", config.AiVehicle);
        Assert.Equal(1000, config.Hz);
        Assert.Equal(47800, config.Port);
        Assert.Equal(8, config.MaxHumans);
        Assert.Equal(WeatherPreset.Dry, config.Weather);
        Assert.Equal(.5f, config.Rubber);
        Assert.Null(config.Key);
        Assert.Equal(IPAddress.Any, config.Bind);
        Assert.Equal(80, config.AiLevel);
        Assert.Equal(1UL, config.AiSeed);
        Assert.Null(config.AiCache);
    }

    [Fact(DisplayName = "server.json : tous les champs, clé en base32 et adresse d'écoute")]
    public void AllFields()
    {
        Assert.True(Parse(Json("\"stage\": \"sebring\", \"laps\": 3, \"ai\": 2, \"hz\": 400, \"port\": 0, \"maxHumans\": 2, \"weather\": \"constant\", \"rubber\": 0, "
            + "\"key\": \"AAAQEAYEAUDAOCAJBIFQYDIOB4\", \"bind\": \"127.0.0.1\", \"aiLevel\": 30, \"aiSeed\": 7, \"aiCache\": \"cache/ai\""), out ServerConfig config, out string error), error);
        Assert.Equal((3, 2, 400, 0, 2), (config.Laps, config.Ai, config.Hz, config.Port, config.MaxHumans));
        Assert.Equal(WeatherPreset.Constant, config.Weather);
        Assert.Equal(Enumerable.Range(0, 16).Select(i => (byte)i), config.Key);
        Assert.Equal(IPAddress.Loopback, config.Bind);
        Assert.Equal((30, 7UL), (config.AiLevel, config.AiSeed));
        Assert.Equal(Path.GetFullPath("cache/ai", TestPaths.Repository), config.AiCache);
    }

    [Theory(DisplayName = "server.json : champ inconnu ou valeur hors bornes refusés avec un message")]
    [InlineData("\"colour\": 1", "colour")]
    [InlineData("\"port\": 70000", "port")]
    [InlineData("\"port\": -1", "port")]
    [InlineData("\"port\": \"47800\"", "port")]
    [InlineData("\"laps\": 0", "laps")]
    [InlineData("\"laps\": 51", "laps")]
    [InlineData("\"ai\": 32", "ai")]
    [InlineData("\"ai\": 30, \"maxHumans\": 8", "maxHumans")]
    [InlineData("\"hz\": 500", "hz")]
    [InlineData("\"maxHumans\": 9", "maxHumans")]
    [InlineData("\"weather\": \"neige\"", "weather")]
    [InlineData("\"rubber\": 1.5", "rubber")]
    [InlineData("\"aiLevel\": 101", "aiLevel")]
    [InlineData("\"aiSeed\": -1", "aiSeed")]
    [InlineData("\"key\": \"AAAA\"", "key")]
    [InlineData("\"bind\": \"pas une adresse\"", "bind")]
    public void Invalid(string fields, string expected)
    {
        Assert.False(Parse(Json(fields), out _, out string error));
        Assert.Contains(expected, error);
    }

    [Fact(DisplayName = "server.json : circuit absent refusé (le programme sort avec le code 2)")]
    public void MissingStage()
    {
        Assert.False(Parse(Json("\"stage\": \"nulle_part\""), out _, out string error));
        Assert.Contains("circuit absent", error);
    }

    [Fact(DisplayName = "server.json : véhicule des IA absent refusé, sans IA il n'est pas lu")]
    public void MissingVehicle()
    {
        Assert.False(Parse(Json("\"aiVehicle\": \"nulle_part\""), out _, out string error));
        Assert.Contains("véhicule", error);
        Assert.True(Parse(Json("\"aiVehicle\": \"nulle_part\", \"ai\": 0"), out _, out error), error);
    }

    [Fact(DisplayName = "server.json : JSON invalide ou racine qui n'est pas un objet refusés")]
    public void NotJson()
    {
        Assert.False(Parse("{ pas du json", out _, out _));
        Assert.False(Parse("[1, 2]", out _, out _));
    }

    [Fact(DisplayName = "server.json : fichier absent refusé avec le chemin")]
    public void MissingFile()
    {
        string path = Path.Combine(Path.GetTempPath(), "rg-absent", ServerConfig.DefaultFile);
        Assert.False(ServerConfig.TryLoad(path, out _, out string error));
        Assert.Contains(path, error);
    }
}
