using RacingGame.AI;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>Plan 141, prompt 01 : une IA doit boucler Sebring (le scénario <c>AiDriverScenarios.VerifySebring</c> n'était plus appelé depuis le retrait du plan 127).</summary>
public sealed class IaSebringTests
{
    private const string VehicleId = "porsche_992_gt3_cup";

    /// <summary>Ligne de l'optimiseur sur le couloir des limites de piste, calculée une fois (environ 7 s).</summary>
    private static readonly Lazy<(DrivableCorridor Corridor, float[] Offsets, DriverCapability Capability, VehicleSpecs Specs)> Line = new(() =>
    {
        VehicleSpecs specs = TestVehicles.Specs(VehicleId);
        StageSetup stage = SebringFixture.Stage.Value;
        DriverCapability capability = AiCapabilities.CapabilityOf(VehicleId, in specs);
        DrivableCorridor corridor = new(stage, TrackLimits.Curbs.ToCorridorOptions(in specs, new CorridorOptions { KeepPinches = true }));
        return (corridor, [.. LineOptimizer.Optimize(corridor, capability).Line.Offsets], capability, specs);
    });

    private static StintRun Drive(bool opponentModel, float brakeFraction, float pace)
    {
        (DrivableCorridor corridor, float[] offsets, DriverCapability capability, VehicleSpecs specs) = Line.Value;
        AiDriver driver = new(in specs, new RacingLine(corridor, offsets), capability, pace, brakeFraction: brakeFraction);
        LapRunOptions options = new() { TireStart = TireStartConditions.Optimal(in specs, 20f), OpponentModel = opponentModel };
        return LapSimulation.RunStint(SebringFixture.Stage.Value, in specs, driver, 1, 1, options);
    }

    [Fact(DisplayName = "IA : la Porsche 992 GT3 Cup boucle Sebring à l'allure 0,8, avec le modèle du joueur et celui des adversaires (freinage robuste, étranglements du couloir gardés)")]
    public async Task Cup_loops_Sebring_with_both_models()
    {
        _ = Line.Value;
        // Les deux modèles tournent en même temps : chacun a son solveur et ne partage que le terrain en lecture.
        Task<StintRun> player = Task.Run(() => Drive(false, SpeedProfile.RobustBrakeFraction, .8f));
        Task<StintRun> opponent = Task.Run(() => Drive(true, SpeedProfile.RobustBrakeFraction, .8f));
        foreach ((string name, StintRun run) in new[] { ("joueur", await player), ("adversaires", await opponent) })
        {
            Assert.False(run.Lost, $"modèle des {name} : relais perdu au nœud {run.LostAtNode} ({run.LossReason}, tour {run.LostAtLap})");
            Assert.Single(run.LapSeconds);
            // Un tour de Sebring en GT3 de course dure entre 2 et 3 minutes à cette allure ; le tour de référence réel est d'environ 2 min.
            Assert.InRange(run.LapSeconds[0], 120, 260);
            Assert.True(run.MaxOffLineMeters < 4f, $"modèle des {name} : écart à la ligne de {run.MaxOffLineMeters:F2} m");
        }
    }
}
