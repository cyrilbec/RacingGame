using System.Globalization;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>
/// Déterminisme au bit près (plan 127, contrat-invariants.md) : deux exécutions se comparent entre elles, jamais à un fichier,
/// et aucune empreinte n'est écrite sur disque.
/// </summary>
[Collection("Determinisme")]
public sealed class DeterminismeTests
{
    private const int SessionHz = 400;

    private static VehicleSpecs Specs() => TestVehicles.Specs(TestVehicles.ReferenceId);

    private static string Key(SolverFingerprintScenarios.Maneuver maneuver, int hz) => $"{maneuver.Name}@{hz}";

    private static Dictionary<string, string> Solveur(VehicleSpecs specs) =>
        SolverFingerprintScenarios.Rates.SelectMany(hz => SolverFingerprintScenarios.Maneuvers.Select(maneuver => (maneuver, hz)))
            .ToDictionary(pair => Key(pair.maneuver, pair.hz), pair => SolverFingerprintScenarios.Fingerprint(specs, pair.maneuver, pair.hz).Sha256);

    private static string Session(VehicleSpecs specs) => PasLegerScenarios.SessionFingerprint(specs, SessionHz);

    private static void Equal(Dictionary<string, string> expected, Dictionary<string, string> actual, string context)
    {
        Assert.Equal(expected.Count, actual.Count);
        foreach ((string key, string hash) in expected)
            Assert.True(actual[key] == hash, $"{context} : empreinte différente pour {key}");
    }

    [Fact(DisplayName = "déterminisme : deux passes identiques dans le même processus (solveur à 400 et 1000 Hz, session à cinq adversaires)")]
    public void Deux_passes_identiques()
    {
        VehicleSpecs specs = Specs();
        Equal(Solveur(specs), Solveur(specs), "deux passes");
        Assert.Equal(Session(specs), Session(specs));
    }

    [Fact(DisplayName = "déterminisme : mêmes empreintes sous fr-FR, tr-TR et la culture invariante")]
    public void Cultures()
    {
        VehicleSpecs specs = Specs();
        List<(Dictionary<string, string> Solver, string Session)> results = [];
        foreach (string name in new[] { "fr-FR", "tr-TR", "" })
        {
            (Dictionary<string, string>, string) result = default;
            Exception? failure = null;
            Thread thread = new(() =>
            {
                try
                {
                    CultureInfo culture = CultureInfo.GetCultureInfo(name);
                    Thread.CurrentThread.CurrentCulture = culture;
                    Thread.CurrentThread.CurrentUICulture = culture;
                    result = (Solveur(specs), Session(specs));
                }
                catch (Exception ex)
                {
                    failure = ex;
                }
            });
            thread.Start();
            thread.Join();
            if (failure is not null) throw new InvalidOperationException($"culture « {name} » : {failure.Message}", failure);
            results.Add(result);
        }
        Equal(results[2].Solver, results[0].Solver, "fr-FR");
        Equal(results[2].Solver, results[1].Solver, "tr-TR");
        Assert.Equal(results[2].Session, results[0].Session);
        Assert.Equal(results[2].Session, results[1].Session);
    }

    [Fact(DisplayName = "déterminisme : l'ordre des manœuvres ne change aucune empreinte (dans l'ordre puis à l'envers)")]
    public void Ordre()
    {
        VehicleSpecs specs = Specs();
        SolverFingerprintScenarios.Maneuver[] maneuvers = SolverFingerprintScenarios.Maneuvers;
        foreach (int hz in SolverFingerprintScenarios.Rates)
        {
            Dictionary<string, string> forward = maneuvers.ToDictionary(m => m.Name, m => SolverFingerprintScenarios.Fingerprint(specs, m, hz).Sha256);
            foreach (SolverFingerprintScenarios.Maneuver maneuver in maneuvers.Reverse())
                Assert.True(forward[maneuver.Name] == SolverFingerprintScenarios.Fingerprint(specs, maneuver, hz).Sha256,
                    $"{maneuver.Name} à {hz} Hz : empreinte changée par l'ordre");
        }
    }

    [Fact(DisplayName = "déterminisme : quatre tâches simultanées sur la même manœuvre donnent l'empreinte séquentielle")]
    public async Task Parallele()
    {
        VehicleSpecs specs = Specs();
        foreach (SolverFingerprintScenarios.Maneuver maneuver in SolverFingerprintScenarios.Maneuvers)
        {
            string sequential = SolverFingerprintScenarios.Fingerprint(specs, maneuver, SessionHz).Sha256;
            using ManualResetEventSlim start = new();
            Task<string>[] tasks = Enumerable.Range(0, 4).Select(_ => Task.Factory.StartNew(() =>
            {
                start.Wait();
                return SolverFingerprintScenarios.Fingerprint(specs, maneuver, SessionHz).Sha256;
            }, TaskCreationOptions.LongRunning)).ToArray();
            start.Set();
            string[] results = await Task.WhenAll(tasks);
            foreach (string result in results)
                Assert.True(result == sequential, $"{maneuver.Name} : empreinte parallèle différente de la séquentielle");
        }
    }
}
