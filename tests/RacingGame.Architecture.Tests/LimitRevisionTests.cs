using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using RacingGame.AI.Limit;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Architecture.Tests;

/// <summary>
/// Garde contre l'oubli des révisions du pilote à la limite (<c>contrat-fichiers.md</c>, § 4) : le SHA-256 des sources couvertes par chaque révision doit
/// rester celui enregistré dans <c>Data/limit-revisions.json</c>. Une source pas encore créée s'ajoute par le prompt qui la crée.
/// </summary>
public sealed class LimitRevisionTests
{
    private const string Message = "résultat changé : augmenter la révision et régénérer ; résultat identique : mettre à jour l'empreinte seule";

    private static readonly string DataPath = Path.Combine(TestPaths.Repository, "tests", "RacingGame.Architecture.Tests", "Data", "limit-revisions.json");

    private static readonly Dictionary<string, string[]> Sources = new()
    {
        ["Probe"] = ["RacingGame.Race.Server/LimitEnvelopeProbe.cs", "RacingGame.AI/Limit/LimitEnvelope.cs", "RacingGame.AI/Limit/SlipRegulator.cs", "RacingGame.AI/Limit/GearSelector.cs"],
        ["Optimizer"] = ["RacingGame.AI/Limit/LimitLineOptimizer.cs", "RacingGame.AI/Limit/LimitPath.cs", "RacingGame.AI/Limit/LimitProfile.cs", "RacingGame.AI/DrivableCorridor.cs"],
        ["Pilot"] =
        [
            "RacingGame.AI/Limit/LimitControl.cs", "RacingGame.AI/Limit/LimitControl.Recovery.cs", "RacingGame.AI/Limit/LimitCourse.cs", "RacingGame.AI/Limit/HybridPlan.cs", "RacingGame.AI/Limit/CornerConfidence.cs", "RacingGame.AI/Limit/LimitTuning.cs",
            "RacingGame.AI/AiDriver.Limit.cs", "RacingGame.AI/Limit/SlipRegulator.cs", "RacingGame.AI/Limit/GearSelector.cs", "RacingGame.AI/Limit/LimitWet.cs", "RacingGame.AI/Limit/ColdTirePlateau.cs",
        ],
    };

    [Theory(DisplayName = "révisions du pilote à la limite : les sources couvertes ont l'empreinte enregistrée")]
    [InlineData("Probe")]
    [InlineData("Optimizer")]
    [InlineData("Pilot")]
    public void Sources_ont_l_empreinte_enregistree(string name)
    {
        JsonNode record = JsonNode.Parse(File.ReadAllText(DataPath))![name]!;
        Assert.True(record["sha256"]!.GetValue<string>() == Fingerprint(name), $"{name} : {Message}");
        Assert.Equal(CurrentRevision(name), record["revision"]!.GetValue<int>());
    }

    /// <summary>SHA-256 des sources couvertes, dans l'ordre de la liste, fins de ligne ramenées à <c>\n</c>.</summary>
    internal static string Fingerprint(string name)
    {
        using IncrementalHash sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (string relative in Sources[name])
        {
            string text = File.ReadAllText(Path.Combine(TestPaths.Source, relative)).Replace("\r\n", "\n");
            sha.AppendData(Encoding.UTF8.GetBytes(text));
        }
        return Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant();
    }

    private static int CurrentRevision(string name) => name switch
    {
        "Probe" => LimitRevisions.Current.Probe,
        "Optimizer" => LimitRevisions.Current.Optimizer,
        _ => LimitRevisions.Current.Pilot,
    };
}
