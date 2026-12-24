using RacingGame.AI;
using Xunit;

namespace RacingGame.AI.Tests;

/// <summary>Empreinte des sources d'une ligne apprise : seul ce qui change la conduite la périme.</summary>
public sealed class EmpreinteSourceTests
{
    private const string Vehicle = """{"physics":{"massKg":1300},"audio":{"gain":1},"dashboardDisplay":{"page":1}}""";
    private const string Stage = """{"id":"essai","nodes":[1,2]}""";

    [Fact(DisplayName = "empreinte de ligne : son, écran de bord et mise en forme ne la changent pas")]
    public void Presentation_NeChangePasLEmpreinte()
    {
        string reference = Hash(Vehicle, Stage);
        Assert.Equal(reference, Hash("""{"physics":{"massKg":1300},"audio":{"gain":2,"engineSynth":{}},"lapTimerDisplay":{},"dashboardLights":[],"lamps":[]}""", Stage));
        Assert.Equal(reference, Hash("{\r\n  \"physics\": { \"massKg\": 1300 }\r\n}\r\n", "{\n  \"id\": \"essai\",\n  \"nodes\": [1, 2]\n}\n"));
    }

    [Fact(DisplayName = "empreinte de ligne : la physique et le circuit la changent")]
    public void PhysiqueEtCircuit_ChangentLEmpreinte()
    {
        string reference = Hash(Vehicle, Stage);
        Assert.NotEqual(reference, Hash("""{"physics":{"massKg":1301}}""", Stage));
        Assert.NotEqual(reference, Hash("""{"physics":{"massKg":1300},"setup":{}}""", Stage));
        Assert.NotEqual(reference, Hash(Vehicle, """{"id":"essai","nodes":[1,3]}"""));
    }

    private static string Hash(string vehicle, string stage)
    {
        string directory = Directory.CreateTempSubdirectory("empreinte").FullName;
        try
        {
            string vehiclePath = Path.Combine(directory, "vehicle.json"), stagePath = Path.Combine(directory, "stage.json");
            File.WriteAllText(vehiclePath, vehicle);
            File.WriteAllText(stagePath, stage);
            return OptimalTrajectoryFile.ComputeSourceHash(vehiclePath, stagePath);
        }
        finally { Directory.Delete(directory, recursive: true); }
    }
}
