using System.Text.Json;
using RacingGame.Physics.Components.Tires;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Ceinture du pneu (anneau rigide, <c>physicsModel.&lt;essieu&gt;.belt</c>) : gain statique, fréquence et amortissement à 1 000 Hz,
/// énergie, souplesse statique, clé absente et instantané.</summary>
public sealed class CeintureTests
{
    private const float Dt = 1f / 1000f;
    private const string Id = TestVehicles.ReferenceId;

    private static (TireBeltModel Model, TireBeltState State, VehicleSpecs Specs, float FrontScale) Configured()
    {
        VehicleSpecs specs = TestVehicles.Specs(Id);
        TireBeltState state = new();
        TireBeltModel model = new();
        model.Configure(state, in specs, out float frontScale, out _);
        return (model, state, specs, frontScale);
    }

    /// <summary>Pôles d'une série d'un système linéaire à deux états par la récurrence <c>x[n+1] = tr·x[n] − det·x[n−1]</c> (moindres carrés).</summary>
    private static (float FrequencyHz, float DampingRatio) Poles(IReadOnlyList<float> x, float dt)
    {
        double a11 = 0, a12 = 0, a22 = 0, b1 = 0, b2 = 0;
        for (int n = 1; n < x.Count - 1; n++)
        {
            double p = x[n], q = x[n - 1], y = x[n + 1];
            a11 += p * p; a12 += -p * q; a22 += q * q; b1 += p * y; b2 += -q * y;
        }
        double det2 = a11 * a22 - a12 * a12, tr = (b1 * a22 - b2 * a12) / det2, det = (a11 * b2 - a12 * b1) / det2;
        double sigma = -Math.Log(det) / (2d * dt), damped = Math.Acos(tr / (2d * Math.Sqrt(det))) / dt;
        double natural = Math.Sqrt(sigma * sigma + damped * damped);
        return ((float)(natural / (2d * Math.PI)), (float)(sigma / natural));
    }

    [Fact(DisplayName = "ceinture : gain statique 1, l'effort du contact arrive tel quel au moyeu")]
    public void Transmit_StaticGainIsOne()
    {
        (TireBeltModel model, _, _, _) = Configured();
        float vertical = 0f, longitudinal = 0f, lateral = 0f, moment = 0f;
        model.Transmit(0, Dt, 4200f, -1800f, 3100f, 42f, out vertical, out longitudinal, out lateral, out moment);
        // Premier pas de contact : les modes sont amorcés à l'équilibre statique, sans correction.
        Assert.Equal(0f, vertical); Assert.Equal(0f, longitudinal); Assert.Equal(0f, lateral); Assert.Equal(0f, moment);
        for (int i = 0; i < 2000; i++)
            model.Transmit(0, Dt, 4200f, -1800f, 3100f, 42f, out vertical, out longitudinal, out lateral, out moment);
        Assert.InRange(MathF.Abs(vertical) + MathF.Abs(longitudinal) + MathF.Abs(lateral) + MathF.Abs(moment), 0f, .05f);
    }

    [Fact(DisplayName = "ceinture : après un échelon d'effort, l'impulsion reçue par le moyeu est celle du contact")]
    public void Transmit_ImpulseIsConserved()
    {
        (TireBeltModel model, _, _, _) = Configured();
        float contactImpulse = 0f, hubImpulse = 0f;
        for (int i = 0; i < 3000; i++)
        {
            float force = i < 200 ? 3000f : 5200f;
            model.Transmit(1, Dt, force, 0f, 0f, 0f, out float delta, out _, out _, out _);
            contactImpulse += force * Dt;
            hubImpulse += (force + delta) * Dt;
        }
        // La ceinture a bougé puis s'est arrêtée : la quantité de mouvement qu'elle porte est revenue à zéro.
        Assert.InRange(MathF.Abs(hubImpulse - contactImpulse), 0f, 2e-3f * contactImpulse);
    }

    [Theory(DisplayName = "ceinture : fréquence et amortissement des modes de translation retrouvés à 1 000 Hz")]
    [InlineData(0, 85f, .15f)]   // vertical
    [InlineData(1, 85f, .10f)]   // longitudinal
    [InlineData(2, 70f, .10f)]   // latéral
    [InlineData(3, 60f, .12f)]   // lacet
    public void Transmit_FrequencyAndDamping_AreRecovered(int mode, float frequencyHz, float dampingRatio)
    {
        (TireBeltModel model, TireBeltState state, _, _) = Configured();
        int index = TireBeltState.FirstMode + 2 * mode;
        state.Data[TireBeltState.Primed] = 1f;
        state.Data[index] = 1e-3f;
        List<float> series = [];
        for (int i = 0; i < 400; i++)
        {
            model.Transmit(0, Dt, 0f, 0f, 0f, 0f, out _, out _, out _, out _);
            series.Add(state.Data[index]);
        }
        (float f, float zeta) = Poles(series, Dt);
        Assert.InRange(f, frequencyHz * .995f, frequencyHz * 1.005f);
        Assert.InRange(zeta, dampingRatio * .98f, dampingRatio * 1.02f);
    }

    [Fact(DisplayName = "ceinture : rotation libre, fréquence et amortissement à 1 000 Hz (trapèze, écart connu)")]
    public void Rotation_FrequencyAndDamping_At1000Hz()
    {
        (TireBeltModel model, TireBeltState state, _, _) = Configured();
        state.Data[TireBeltState.Windup] = .01f;
        float rim = 0f;
        List<float> series = [];
        for (int i = 0; i < 400; i++)
        {
            model.SolveRotation(0, rim, 0f, 0f, Dt, out float rimNext, out float beltNext);
            float windup = model.NextWindup(0, rim, rimNext, beltNext, Dt);
            model.CommitRotation(0, windup, beltNext);
            rim = rimNext;
            series.Add(windup);
        }
        (float f, float zeta) = Poles(series, Dt);
        // Cible 80 Hz et 0,10 ; la règle du trapèze décale la fréquence de −2 % et l'amortissement de −4 % à cette cadence.
        Assert.InRange(f, 80f * .97f, 80f * 1.005f);
        Assert.InRange(zeta, .10f * .9f, .10f * 1.02f);
    }

    [Fact(DisplayName = "ceinture : rotation, couple constant, l'enroulement se stabilise à T/k sans dérive des vitesses")]
    public void Rotation_StaticGainIsOne()
    {
        (TireBeltModel model, TireBeltState state, _, _) = Configured();
        const float torque = 800f;
        float rim = 0f, belt = 0f, windup = 0f;
        for (int i = 0; i < 3000; i++)
        {
            model.SolveRotation(0, rim, torque, torque, Dt, out float rimNext, out float beltNext);
            windup = model.NextWindup(0, rim, rimNext, beltNext, Dt);
            model.CommitRotation(0, windup, beltNext);
            rim = rimNext; belt = beltNext;
        }
        // Couple moteur égal au couple de contact : la roue n'accélère pas, la jante et la ceinture tournent à la même vitesse (0).
        Assert.InRange(MathF.Abs(rim), 0f, 1e-3f);
        Assert.InRange(MathF.Abs(belt), 0f, 1e-3f);
        Assert.True(windup > 0f && windup < .05f, $"enroulement {windup}");
    }

    [Fact(DisplayName = "ceinture : sans entrée, l'énergie du mode latéral ne croît jamais")]
    public void Transmit_EnergyNeverGrowsWithoutInput()
    {
        (TireBeltModel model, TireBeltState state, VehicleSpecs specs, _) = Configured();
        float mass = specs.PhysicsModel!.Front.Belt!.MassShare * specs.FrontUnsprungWheel!.Value.MassKg;
        float omega = 2f * MathF.PI * 70f, stiffness = mass * omega * omega;
        int index = TireBeltState.FirstMode + 2 * 2;
        state.Data[TireBeltState.Primed] = 1f;
        state.Data[index] = 2e-3f; state.Data[index + 1] = .3f;
        double Energy() => .5 * mass * state.Data[index + 1] * state.Data[index + 1] + .5 * stiffness * state.Data[index] * state.Data[index];
        double previous = Energy();
        for (int i = 0; i < 1000; i++)
        {
            model.Transmit(0, Dt, 0f, 0f, 0f, 0f, out _, out _, out _, out _);
            double energy = Energy();
            Assert.True(energy <= previous * (1d + 1e-5), $"énergie {energy} au pas {i}, précédente {previous}");
            previous = energy;
        }
    }

    [Fact(DisplayName = "ceinture : la souplesse statique n'est pas comptée deux fois (série ressort ceinture/jante et brosse = manifeste)")]
    public void Compliance_IsNotCountedTwice()
    {
        var (_, _, specs, scale) = Configured();
        PhysicsModelAxleSpecs front = specs.PhysicsModel!.Front;
        TireBeltSpecs belt = front.Belt!;
        float inertia = specs.GetTireModel(true).InertiaKgM2, beltInertia = belt.InertiaShare * inertia;
        float reduced = (inertia - beltInertia) * beltInertia / inertia;
        float omega = 2f * MathF.PI * belt.Rotation!.Value.FrequencyHz, stiffness = reduced * omega * omega, radius = specs.WheelRadius(true);
        float patch = front.CarcassLongitudinalStiffnessNPerM * scale;
        float series = 1f / patch + radius * radius / stiffness;
        Assert.True(scale > 1f);
        Assert.InRange(series * front.CarcassLongitudinalStiffnessNPerM, .9999f, 1.0001f);
    }

    private static VehicleSpecs WithoutBelt(VehicleSpecs specs)
    {
        PhysicsModelSpecs model = specs.PhysicsModel!;
        specs.PhysicsModel = model.WithAxles(model.Front.WithBelt(null), model.Rear.WithBelt(null));
        return specs;
    }

    private static byte[] Drive(VehicleSpecs specs, int steps, out float[] state)
    {
        SolverFingerprintScenarios.Maneuver maneuver = SolverFingerprintScenarios.Maneuvers[1];
        (VehicleSimulator solver, _) = SolverFingerprintScenarios.Create(specs, maneuver);
        for (int i = 0; i < steps; i++)
        {
            DriverInputs inputs = maneuver.Inputs(i * Dt, specs.SteeringRatio);
            solver.Step(Dt, in inputs);
        }
        state = (float[])solver.ModelState.Belt.Data.Clone();
        byte[] bytes = new byte[solver.StateSizeBytes];
        solver.SaveState(bytes);
        return bytes;
    }

    [Fact(DisplayName = "ceinture : sans roue non suspendue (solide unique), la ceinture reste inactive ; avec une masse nulle, l'erreur reste claire")]
    public void Configure_WithoutUnsprungWheel_IsInactive()
    {
        VehicleSpecs specs = TestVehicles.Specs(Id);
        UnsprungWheelSpecs massless = specs.GetUnsprungWheel(true)!.Value with { MassKg = 0f };
        specs.FrontUnsprungWheel = specs.RearUnsprungWheel = null;
        TireBeltModel model = new();
        model.Configure(new TireBeltState(), in specs, out float frontScale, out float rearScale);
        Assert.False(model.AnyActive);
        Assert.Equal(1f, frontScale);
        Assert.Equal(1f, rearScale);
        specs.FrontUnsprungWheel = specs.RearUnsprungWheel = massless;
        ArgumentException error = Assert.Throws<ArgumentException>(() => model.Configure(new TireBeltState(), in specs, out _, out _));
        Assert.Contains("masse non suspendue", error.Message);
    }

    [Fact(DisplayName = "ceinture : voiture arrêtée freinée, volant braqué et tenu, le couple de colonne ne vibre pas (sens de défilement de la brosse)")]
    public void Standstill_HeldSteering_TorqueDoesNotRing()
    {
        // Jante tenue à zéro par le frein, la ceinture n'a qu'un enroulement de quelques µrad/s dont le signe basculait à chaque demi-période : la brosse
        // inversait le sens de défilement de ses éléments et le couple de colonne vibrait de 15,7 mN·m efficaces (0,6 mN·m sans la clé belt).
        // Sans les cylindres : leurs à-coups au ralenti secouent la caisse, ce que ce test ne mesure pas.
        VehicleSpecs specs = TestVehicles.Specs(Id);
        specs.EngineCylinders = null;
        VehicleSimulator car = RacingGame.Harness.CalibrationBenchSetup.NewSim(specs, null);
        List<float> torque = [];
        for (int tick = 0; tick < 6000; tick++)
        {
            car.SetDriverInputs(new DriverInputs { SteeringWheelAngleRad = .03f * MathF.Min(tick / 1000f, 1f), Brake = 1f });
            car.Step(Dt);
            if (tick >= 4000) torque.Add(car.ReadSnapshot().ForceFeedback!.Value.SteeringWheelTorqueNm);
        }
        // Ondulation : écart à la moyenne glissante sur 0,2 s (le relâchement lent de la gomme n'en fait pas partie).
        double sum = 0;
        int count = 0;
        for (int i = 100; i < torque.Count - 100; i++)
        {
            float average = 0f;
            for (int j = -100; j <= 100; j++) average += torque[i + j];
            average /= 201f;
            sum += (torque[i] - average) * (torque[i] - average);
            count++;
        }
        Assert.InRange(MathF.Sqrt((float)(sum / count)), 0f, .003f);
    }

    [Fact(DisplayName = "ceinture : clé absente, aucun état de ceinture et deux courses identiques au bit près")]
    public void AbsentKey_LeavesNoTraceAndIsDeterministic()
    {
        VehicleSpecs plain = WithoutBelt(TestVehicles.Specs(Id));
        byte[] first = Drive(plain, 1500, out float[] belt);
        byte[] second = Drive(plain, 1500, out _);
        Assert.All(belt, value => Assert.Equal(0f, value));
        Assert.True(first.AsSpan().SequenceEqual(second));
    }

    [Fact(DisplayName = "ceinture : avec la clé, la ceinture vit et l'instantané la restitue")]
    public void Snapshot_RestoresBeltState()
    {
        VehicleSpecs specs = TestVehicles.Specs(Id);
        SolverFingerprintScenarios.Maneuver maneuver = SolverFingerprintScenarios.Maneuvers[1];
        (VehicleSimulator a, _) = SolverFingerprintScenarios.Create(specs, maneuver);
        for (int i = 0; i < 1500; i++)
        {
            DriverInputs inputs = maneuver.Inputs(i * Dt, specs.SteeringRatio);
            a.Step(Dt, in inputs);
        }
        Assert.Contains(a.ModelState.Belt.Data, value => value != 0f);
        byte[] saved = new byte[a.StateSizeBytes];
        a.SaveState(saved);
        (VehicleSimulator b, _) = SolverFingerprintScenarios.Create(specs, maneuver);
        b.LoadState(saved);
        Assert.True(a.ModelState.Belt.Data.AsSpan().SequenceEqual(b.ModelState.Belt.Data));
        for (int i = 1500; i < 1800; i++)
        {
            DriverInputs inputs = maneuver.Inputs(i * Dt, specs.SteeringRatio);
            a.Step(Dt, in inputs);
            b.Step(Dt, in inputs);
        }
        byte[] ending = new byte[a.StateSizeBytes], other = new byte[b.StateSizeBytes];
        a.SaveState(ending);
        b.SaveState(other);
        Assert.True(ending.AsSpan().SequenceEqual(other));
    }

    [Theory(DisplayName = "manifeste : ceinture sur les trois GT3, absente de l'IndyCar")]
    [InlineData("2024_porsche_992_gt3_r", true)]
    [InlineData("mercedes_amg_gt3", true)]
    [InlineData("porsche_992_gt3_cup", true)]
    [InlineData("indycar_2026_road", false)]
    public void Manifest_BeltOnGt3Only(string id, bool expected)
    {
        PhysicsModelSpecs model = TestVehicles.Specs(id).PhysicsModel!;
        Assert.Equal(expected, model.Front.Belt is not null && model.Rear.Belt is not null);
        if (expected) Assert.Equal(80f, model.Front.Belt!.Rotation!.Value.FrequencyHz);
    }

    private static void Reject(string json, string fragment)
    {
        using JsonDocument document = JsonDocument.Parse($"{{ \"belt\": {json} }}");
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => PhysicsModelBeltParser.Parse(document.RootElement, "physicsModel.front"));
        Assert.Contains(fragment, error.Message);
    }

    [Fact(DisplayName = "ceinture : le chargeur refuse une clé inconnue, une valeur hors bornes et un bloc sans mode")]
    public void Parser_RejectsInvalidBlocks()
    {
        Reject("{ \"massShare\": 0.1, \"inertiaShare\": 0.3, \"flex\": {} }", "physicsModel.front.belt.flex");
        Reject("{ \"massShare\": 0.1, \"inertiaShare\": 0.3, \"lateral\": { \"frequencyHz\": 70, \"dampingRatio\": 1.5 } }", "dampingRatio");
        Reject("{ \"inertiaShare\": 0.3, \"lateral\": { \"frequencyHz\": 70, \"dampingRatio\": 0.1 } }", "massShare is required");
        Reject("{ \"massShare\": 0.1, \"inertiaShare\": 0.3 }", "at least one mode");
    }
}
