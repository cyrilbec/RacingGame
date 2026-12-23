using System.Diagnostics;
using System.Globalization;
using RacingGame.Harness;
using RacingGame.Physics;
using RacingGame.Physics.Components.Tires;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Bench;

/// <summary>
/// Banc du coût du pneu à brosses : appel direct de <see cref="DiscreteBrushModel.Step"/> sur un balayage de glissements (µs par appel) et pas complet de la voiture
/// en virage (µs par pas). Information seulement : à comparer en alternant deux copies (avant et après), jamais une mesure seule.
/// </summary>
internal static class BrushCostBench
{
    /// <summary>Un cas du banc : la voiture, et le nombre d'éléments de brosse (32 pour le joueur, 10 pour un adversaire).</summary>
    public static void Run(string vehicle, VehicleSpecs specs, int elements)
    {
        (double reference, double fast) = ModelMicroseconds(specs, elements);
        double step = StepMicroseconds(specs, elements);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"  ~ brosse {vehicle} {elements} éléments : référence {reference:F2} µs, rapide {fast:F2} µs par appel (balayage, {fast / reference - 1:+0.0%;-0.0%}) ; pas complet en virage {step:F2} µs ; quatre roues {4 * fast:F1} µs ({4 * fast / step * 100:F0} % du pas)"));
    }

    /// <summary>Coût d'un appel du modèle sur le balayage, pour le calcul de référence (élément par élément, sans raccourci) et le calcul rapide, en fenêtres alternées dans le même processus (minimum de six fenêtres).</summary>
    private static (double Reference, double Fast) ModelMicroseconds(VehicleSpecs specs, int elements)
    {
        bool bands = elements >= PhysicsModelRevision.ElementCount;
        PhysicsModelSpecs physics = specs.PhysicsModel!;
        int ribs = bands ? Math.Max(physics.Front.ContactPatch?.Ribs ?? 1, physics.Rear.ContactPatch?.Ribs ?? 1) : 1;
        const int stride = 2 * DiscreteBrushModel.MaxElements;
        DiscreteBrushModel Create(bool fast) => new(new float[8], new float[4], new float[4 * ribs * stride], new int[4 * ribs], elements, ribs, bands, fast);
        DiscreteBrushModel reference = Create(false), fast = Create(true);
        TireSurfaceContact[] surfaces = [new() { Weight = 1f, Profile = specs.TarmacDryProfile, GripScale = 1f, Paved = true }];
        float[] lanes = [88f, 92f, 88f];
        TireModelSettings tire = specs.GetTireModel(true);
        // Balayage : dérive de 0,3° à 9°, freinage ou traction, charge de 2,5 à 6 kN, carrossage rentrant, sur huit états tournants.
        const int states = 8;
        float[] load = new float[states], lateral = new float[states], slip = new float[states], camber = new float[states];
        for (int i = 0; i < states; i++)
        {
            load[i] = 2500f + 500f * i;
            lateral[i] = 55f * MathF.Tan((.3f + 1.2f * i) * MathF.PI / 180f) * (i % 2 == 0 ? 1f : -1f);
            slip[i] = (i % 3 - 1) * 1.5f * i;
            camber[i] = .02f + .004f * i;
        }
        int calls = elements >= 32 ? (ribs > 1 ? 20_000 : 60_000) : 120_000;
        double Window(DiscreteBrushModel brush)
        {
            long start = Stopwatch.GetTimestamp();
            for (int c = 0; c < calls; c++)
            {
                int s = (c >> 6) & (states - 1), wheel = c & 3;
                bool front = wheel < 2;
                PhysicsModelAxleSpecs axle = front ? physics.Front : physics.Rear;
                TireTangentInput input = new(surfaces, load[s], 55f, lateral[s], 55f, slip[s], camber[s], 1f, 0f, 0f, .001f, specs.WheelRadius(front), 300_000f, front,
                    0f, .3f, 0f, bands && axle.LocalFriction is not null ? lanes : default, tire);
                brush.Step(wheel, in input, axle);
            }
            return Stopwatch.GetElapsedTime(start).TotalMicroseconds / calls;
        }
        Window(reference);
        Window(fast);
        double bestReference = double.MaxValue, bestFast = double.MaxValue;
        for (int i = 0; i < 6; i++)
        {
            bestReference = Math.Min(bestReference, Window(reference));
            bestFast = Math.Min(bestFast, Window(fast));
        }
        return (bestReference, bestFast);
    }

    private static double StepMicroseconds(VehicleSpecs specs, int elements)
    {
        const int hz = 1000;
        VehicleSimulator sim = new(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry), AdvancesTrackState: elements >= PhysicsModelRevision.ElementCount, BrushElements: elements));
        sim.ResetVehicle(new System.Numerics.Vector3(0f, 0f, specs.CenterOfMassHeightMeters - .03f), System.Numerics.Quaternion.Identity);
        sim.SetDriverInputs(new DriverInputs { RequestedGear = 0 });
        for (int i = 0; i < 2 * hz; i++) sim.Step(1f / hz);
        RollingStart.Drive(sim, specs, 150f / 3.6f, hz, limitWheelspin: true);
        // Virage en S : volant sinusoïdal, gaz partiels ; la même manœuvre à chaque fenêtre (l'état dérive peu).
        int gear = 3;
        float cooldown = 0f;
        double Window(int offset)
        {
            long start = Stopwatch.GetTimestamp();
            for (int i = 0; i < 4 * hz; i++)
            {
                float t = (offset + i) / (float)hz;
                float wheel = .35f * MathF.Sin(2f * MathF.PI * t / 4f) * specs.SteeringRatio * .25f, rpm = sim.ReadSnapshot().EngineRpm;
                cooldown = MathF.Max(0f, cooldown - 1f / hz);
                if (cooldown <= 0f && gear < specs.ForwardGearRatios!.Length && rpm > specs.EngineRedlineRpm * .9f) { gear++; cooldown = .3f; }
                else if (cooldown <= 0f && gear > 1 && rpm < specs.EngineRedlineRpm * .55f) { gear--; cooldown = .3f; }
                sim.SetDriverInputs(new DriverInputs { RequestedGear = gear, Throttle = .3f, SteeringWheelAngleRad = wheel });
                sim.Step(1f / hz);
            }
            double total = Stopwatch.GetElapsedTime(start).TotalMicroseconds / (4 * hz);
            return total;
        }
        Window(0);
        double best = double.MaxValue;
        for (int i = 1; i <= 3; i++) best = Math.Min(best, Window(4 * hz * i));
        return best;
    }
}
