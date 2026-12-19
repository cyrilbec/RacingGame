using RacingGame.Physics;
using System.Numerics;
using System.Reflection;
using RacingGame.Frontend;
using RacingGame.Host;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Dashboard;
using RacingGame.Physics.Presentation;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Host.Tests;

/// <summary>
/// Équivalence du tableau de bord, du chrono et des entrées : sur 600 images pilotées, les 29 valeurs et le masque de
/// <see cref="DashboardView"/> égalent <see cref="DashboardSignals"/> (plus l'état de la spéciale et l'écart que le client y écrivait) ;
/// <see cref="DashboardSignalId"/> jumelle <see cref="DashboardSignal"/> par réflexion ; <see cref="StageView"/> égale
/// <see cref="StageStatus"/> ; <see cref="InputsView"/> égale <see cref="InputHudState"/> pour une suite de commandes scriptée.
/// </summary>
internal static class FrontiereTableauScenarios
{
    private const int Frames = 600, SubSteps = 16;
    private const float SimStep = 1f / 1000f;
    // Valeur relevée sur le code d'avant migration (Porsche 992 GT3 R) puis figée.
    private const int ReferenceAvailableSignals = 27;

    public static void Verify(VehicleSpecs specs)
    {
        VerifyIds();
        VerifyDashboard(specs);
        VerifyStage();
        VerifyInputs();
    }

    private static void VerifyIds()
    {
        FieldInfo[] fields = typeof(DashboardSignal).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral && f.FieldType == typeof(string)).ToArray();
        string[] names = Enum.GetNames<DashboardSignalId>();
        Require(fields.Length == DashboardSignal.Count && names.Length == DashboardSignal.Count,
            $"{fields.Length} constantes, {names.Length} identifiants (attendu {DashboardSignal.Count})");
        foreach (FieldInfo field in fields)
        {
            Require(Enum.TryParse(field.Name, out DashboardSignalId id), $"{field.Name} absent de DashboardSignalId");
            string text = (string)field.GetRawConstantValue()!;
            Require((int)id == DashboardSignal.IndexOf(text), $"{field.Name} : valeur {(int)id} au lieu de {DashboardSignal.IndexOf(text)}");
            Require(DashboardSignal.TryGetIndex(text, out int index) && index == (int)id, $"TryGetIndex({text})");
        }
        Require(!DashboardSignal.TryGetIndex("inconnu", out _), "TryGetIndex d'un nom inconnu doit échouer");
    }

    private static void VerifyDashboard(VehicleSpecs specs)
    {
        VehicleSimulator sim = new(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry)));
        sim.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters), Quaternion.Identity));
        EngineCoordinates coordinates = new(EngineAxes.Godot);
        CameraPose camera = new(Vector3.Zero, Quaternion.Identity, 60f);
        FrameView view = default;
        int maxAvailable = 0;
        for (int frame = 0; frame < Frames; frame++)
        {
            DriverInputs inputs = new() { RequestedGear = frame < 200 ? 1 : 2, Throttle = 0.8f, SteeringWheelAngleRad = 0.4f * MathF.Sin(frame * 0.03f) };
            VehicleFrame published = default;
            for (int i = 0; i < SubSteps; i++) published = sim.Step(SimStep, in inputs);
            StageStatus status = Status(frame);
            FrameViewBuilder.Fill(in published, in status, frame, 1, frame * SubSteps * SimStep, in camera, coordinates, ref view);

            // Ancien code de RacingGameRoot.cs : signaux du solveur, état de la spéciale puis écart.
            DashboardSignals reference = published.Presentation.Dashboard;
            reference.Set(DashboardSignal.StageState, status.IsFinished ? 2f : status.IsRunning ? 1f : 0f);
            if (status.DeltaSeconds is { } delta) reference.Set(DashboardSignal.LapDeltaSeconds, (float)delta);
            int available = 0;
            for (int i = 0; i < DashboardSignal.Count; i++)
            {
                bool expected = reference.TryGet(i, out float expectedValue);
                bool actual = view.Dashboard.TryGet((DashboardSignalId)i, out float actualValue);
                Require(expected == actual, $"image {frame}, signal {DashboardSignal.NameOf(i)} : disponibilité {actual} au lieu de {expected}");
                Require(BitConverter.SingleToInt32Bits(expectedValue) == BitConverter.SingleToInt32Bits(actualValue),
                    $"image {frame}, signal {DashboardSignal.NameOf(i)} : {actualValue:R} au lieu de {expectedValue:R}");
                Require(((view.Dashboard.AvailableMask >> i) & 1UL) == (expected ? 1UL : 0UL), $"image {frame}, signal {i} : masque");
                if (expected) available++;
            }
            Require(view.Dashboard.AvailableMask >> DashboardSignal.Count == 0, "bits du masque au-delà des signaux");
            maxAvailable = Math.Max(maxAvailable, available);
        }
        Require(maxAvailable == ReferenceAvailableSignals, $"{maxAvailable} signaux disponibles au lieu de {ReferenceAvailableSignals}");
        Console.WriteLine($"  tableau de bord : {Frames} images, {maxAvailable}/{DashboardSignal.Count} signaux disponibles, égaux au bit près");
    }

    private static StageStatus Status(int frame) => frame switch
    {
        < 100 => new StageStatus(false, false, 0, 3, 0d, null, 0f),
        < 450 => new StageStatus(true, false, frame / 150, 3, (frame - 100) * 0.016d, frame < 300 ? null : 91.5d, (frame - 100) / 400f)
            { DeltaSeconds = frame < 200 ? null : -0.25d * (frame - 200) / 100 },
        _ => new StageStatus(false, true, 3, 3, 5.6d, 5.6d, 1f) { DeltaSeconds = -0.4d }
    };

    private static void VerifyStage()
    {
        FrameView view = default;
        EngineCoordinates coordinates = new(EngineAxes.Godot);
        CameraPose camera = new(Vector3.Zero, Quaternion.Identity, 60f);
        VehicleFrame vehicle = default;
        for (int frame = 0; frame < Frames; frame += 7)
        {
            StageStatus status = Status(frame);
            FrameViewBuilder.Fill(in vehicle, in status, frame, 1, 0d, in camera, coordinates, ref view, new FrameInputs(SimulationRunning: frame % 2 == 0));
            StageView stage = view.Stage;
            Require(stage.IsRunning == status.IsRunning && stage.IsFinished == status.IsFinished, $"image {frame} : état de la spéciale");
            Require(stage.ElapsedSeconds == status.ElapsedSeconds && stage.Delta == status.DeltaSeconds && stage.Best == status.BestSeconds,
                $"image {frame} : temps, écart ou meilleur temps");
            Require(stage.Progress01 == status.Progress && stage.CheckpointsPassed == status.CheckpointsPassed && stage.CheckpointCount == status.CheckpointCount,
                $"image {frame} : progression et portes");
            Require(stage.SimulationActive == (frame % 2 == 0), $"image {frame} : simulation active");
        }
        Console.WriteLine("  chrono : StageView égale StageStatus (état, temps, écart, meilleur temps, progression, portes)");
    }

    private static void VerifyInputs()
    {
        FrameView view = default;
        EngineCoordinates coordinates = new(EngineAxes.Godot);
        CameraPose camera = new(Vector3.Zero, Quaternion.Identity, 60f);
        VehicleFrame vehicle = default;
        for (int step = 0; step < 200; step++)
        {
            InputHudState hud = new(MathF.Sin(step * 0.1f), (step % 50) / 50f, step is >= 80 and < 120 ? 1f : 0f,
                step < 20 ? 1f - step / 20f : 0f, step > 150 ? 1f : 0f, step % 3 == 0);
            FrameInputs inputs = new FrameInputs(InputHudVisible: hud.Visible, SuspensionHubVisible: step % 5 == 0, TyresHudVisible: step % 7 != 0).WithCommands(in hud);
            FrameViewBuilder.Fill(in vehicle, default, step, 1, 0d, in camera, coordinates, ref view, in inputs);
            InputsView actual = view.Inputs;
            Require(actual.Steering01 == hud.Steering && actual.Throttle01 == hud.Throttle && actual.Brake01 == hud.Brake && actual.Clutch01 == hud.Clutch
                && actual.Handbrake01 == hud.Handbrake, $"pas {step} : commandes");
            Require((actual.InputHudVisible != 0) == hud.Visible && (actual.SuspensionHubVisible != 0) == (step % 5 == 0)
                && (actual.TyresHudVisible != 0) == (step % 7 != 0), $"pas {step} : drapeaux de visibilité");
        }
        Console.WriteLine("  entrées : InputsView égale InputHudState sur 200 pas scriptés");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
