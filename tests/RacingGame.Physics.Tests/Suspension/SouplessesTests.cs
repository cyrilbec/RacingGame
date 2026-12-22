using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Nodes;
using RacingGame.Physics.Components.Chassis;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>
/// Chantier « souplesses » : amortisseur à quatre pentes résolu exactement (même effort sur la roue et la caisse), frottement sec des
/// amortisseurs (Dahl), souplesse de train et torsion du châssis. Chaque comportement : une loi pure, puis la voiture entière (arrêt sans
/// vibration, énergie non croissante, clé absente sans effet, instantané restauré).
/// </summary>
public sealed class SouplessesTests
{
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_velocity")] private static extern ref Vector3 Velocity(VehicleSimulator s);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_position")] private static extern ref Vector3 Position(VehicleSimulator s);

    private sealed class Flat : ITrackQuery
    {
        public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
        {
            sample = new TrackSurfaceSample { HeightMeters = 0f, Normal = Vector3.UnitZ, GripScale = 1f, Surface = SurfaceType.TarmacDry, SurfaceRoughness = 1f };
            return true;
        }
    }

    /// <summary>Manifeste de la voiture de référence, éventuellement modifié (JSON) avant chargement.</summary>
    private static VehicleSpecs Specs(Action<JsonNode>? edit = null)
    {
        JsonNode vehicle = JsonNode.Parse(File.ReadAllText(TestPaths.VehicleManifest(TestVehicles.ReferenceId)))!;
        edit?.Invoke(vehicle);
        return VehicleConfigLoader.LoadPackage(new MemoryStream(Encoding.UTF8.GetBytes(vehicle.ToJsonString()))).Physics.ToVehicleSpecs();
    }

    private static void RemoveSouplesses(JsonNode vehicle)
    {
        JsonNode physics = vehicle["physics"]!;
        physics.AsObject().Remove("chassis");
        foreach (string axle in new[] { "front", "rear" })
            physics["suspension"]![axle]!.AsObject().Remove("damperFriction");
    }

    private static void RemoveMountCompliance(JsonNode vehicle)
    {
        foreach (string axle in new[] { "front", "rear" })
        {
            JsonObject block = vehicle["physicsModel"]![axle]!.AsObject();
            foreach (string key in block.Select(p => p.Key).Where(k => k.StartsWith("mount", StringComparison.Ordinal)).ToArray()) block.Remove(key);
        }
    }

    private static VehicleSimulator Settled(VehicleSpecs specs, float seconds = 3f)
    {
        float sag = float.Lerp(specs.EstimateStaticRideHeight(false).RideHeightLossMeters, specs.EstimateStaticRideHeight(true).RideHeightLossMeters,
            specs.FrontWeightDistribution);
        var car = new VehicleSimulator(new SimulationSetup(specs, new Flat()));
        car.Reset(new VehicleSpawn(new Vector3(0, 0, specs.CenterOfMassHeightMeters - sag), Quaternion.Identity, 0));
        for (int i = 0; i < (int)(seconds * 1000f); i++) car.Step(0.001f, default);
        return car;
    }

    // ---- Amortisseur à quatre pentes : pas implicite exact -------------------------------------------------------------

    [Fact(DisplayName = "amortisseur à quatre pentes : le pas implicite résout la loi, au genou et au changement de signe")]
    public void KneeDamper_ImplicitStepSolvesTheLaw()
    {
        HydraulicDamperSpecs damper = Specs().GetSuspension(true).HydraulicDampers;
        const double mass = 38.0, dt = 0.001, ratio = 0.7, stiffness = 3e5, damping = 1300.0;
        foreach (double speed in new[] { 0.6, 0.12, 0.03, 0.0, -0.03, -0.12, -0.6 })
        foreach (double push in new[] { -4000.0, -300.0, 0.0, 300.0, 4000.0 })
        {
            double change = VerticalDynamics.ImplicitKneeSpeedChange(in damper, ratio, mass, push, speed, damping, stiffness, dt, out double force);
            double end = speed + change;
            // Équation du pas : A (u − v) + dt F(u) = dt (g − dt k v), avec F la loi ramenée à la course.
            double a = mass + dt * damping + dt * dt * stiffness;
            double law = ratio * damper.KneeForce((float)(ratio * end));
            double residual = a * change + dt * law - dt * (push - dt * stiffness * speed);
            Assert.True(Math.Abs(residual) < 2e-3 * Math.Max(1.0, Math.Abs(dt * push)), $"v={speed} g={push} : résidu {residual:G3}");
            Assert.True(Math.Abs(force - law) < 1e-2 * Math.Max(1.0, Math.Abs(law)), $"v={speed} g={push} : effort rendu {force:F2} N, loi {law:F2} N");
        }
    }

    [Fact(DisplayName = "amortisseur à quatre pentes : loi linéaire = pas implicite classique")]
    public void KneeDamper_LinearLawMatchesPlainImplicitStep()
    {
        HydraulicDamperSpecs linear = new(9000f, 9000f, 9000f, 0.9f, 10000f, 3f) { ReboundFastNsPerMeter = 9000f, KneeSpeedMetersPerSecond = 0.05f };
        const double mass = 40.0, dt = 0.001, stiffness = 2e5, damping = 1000.0, speed = 0.2, push = 500.0;
        double change = VerticalDynamics.ImplicitKneeSpeedChange(in linear, 1.0, mass, push, speed, damping, stiffness, dt, out _);
        double classic = VerticalDynamics.ImplicitSpeedChange(mass, push - 9000.0 * speed, speed, damping + 9000.0, stiffness, dt);
        Assert.True(Math.Abs(change - classic) < 1e-9, $"{change} contre {classic}");
    }

    // ---- Frottement sec (Dahl) -----------------------------------------------------------------------------------------

    [Fact(DisplayName = "frottement sec : Dahl borné, exact, sans fluage, dissipatif sur un cycle")]
    public void DamperFriction_DahlLaw()
    {
        DamperFrictionSpecs friction = new() { ForceN = 80f, PreSlidingMeters = 0.0003f };
        Assert.Equal(25f, friction.Advance(25f, 0f));
        float force = 0f;
        for (int i = 0; i < 2000; i++) force = friction.Advance(force, 1e-4f);
        Assert.InRange(force, 79.9f, 80f);
        // Exacte : deux demi-déplacements = un déplacement, quel que soit le découpage.
        Assert.True(Math.Abs(friction.Advance(friction.Advance(0f, 2e-4f), 2e-4f) - friction.Advance(0f, 4e-4f)) < 1e-3f);
        // Un seul pas énorme ne dépasse jamais la borne.
        Assert.InRange(friction.Advance(-80f, 5f), 79.99f, 80f);
        // Cycle fermé : le travail de la force sur un aller-retour est positif (énergie dissipée), l'effort reste borné.
        double work = 0;
        force = 0f;
        foreach (float step in new[] { 1e-5f, -1e-5f })
            for (int i = 0; i < 100; i++) { float next = friction.Advance(force, step); work += 0.5 * (force + next) * step; force = next; Assert.True(Math.Abs(force) <= 80.001f); }
        Assert.True(work > 0.0);
        Assert.True(friction.Tangent(0f, 1f) > friction.Tangent(79f, 1f), "la pente de montée décroît en approchant de la borne");
    }

    [Fact(DisplayName = "frottement sec : lu par essieu, refusé hors plage")]
    public void DamperFriction_IsReadAndValidated()
    {
        VehicleSpecs specs = Specs();
        Assert.True(specs.GetSuspension(true).DamperFriction is { ForceN: > 0f });
        Assert.True(specs.GetSuspension(false).DamperFriction is { ForceN: > 0f });
        Assert.Null(Specs(RemoveSouplesses).GetSuspension(true).DamperFriction);
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => Specs(v =>
            v["physics"]!["suspension"]!["front"]!["damperFriction"] = new JsonObject { ["forceN"] = 80f, ["preSlidingMeters"] = 0f }));
        Assert.Contains("damperFriction", error.Message);
    }

    // ---- Voiture entière -----------------------------------------------------------------------------------------------

    [Fact(DisplayName = "souplesses : à l'arrêt la voiture se pose sans vibration ni dérive")]
    public void AtRest_NoVibrationNoDrift()
    {
        VehicleSimulator car = Settled(Specs());
        float z0 = Position(car).Z, maxSpeed = 0f, drift = 0f;
        for (int i = 0; i < 1000; i++)
        {
            car.Step(0.001f, default);
            maxSpeed = MathF.Max(maxSpeed, MathF.Abs(Velocity(car).Z));
            drift = MathF.Max(drift, MathF.Abs(Position(car).Z - z0));
        }
        Assert.True(maxSpeed < 1e-3f, $"vitesse verticale à l'arrêt {maxSpeed:G3} m/s");
        Assert.True(drift < 5e-5f, $"dérive de {drift * 1e6f:F1} µm en 1 s");
        float[] state = car.ModelState.SoftnessState;
        for (int wheel = 0; wheel < 4; wheel++) Assert.True(Math.Abs(state[wheel]) <= 90.001f, $"effort de Dahl {state[wheel]}");
        Assert.True(Math.Abs(state[4]) < 2e-3f && Math.Abs(state[5]) < 1e-3f, $"torsion {state[4]:G3} rad à l'arrêt");
    }

    [Fact(DisplayName = "souplesses : après un choc l'énergie mécanique ne croît pas")]
    public void AfterAKick_EnergyDoesNotGrow()
    {
        VehicleSimulator car = Settled(Specs());
        Velocity(car) += new Vector3(0, 0, -0.4f);
        double previous = car.MechanicalEnergyJoules();
        double worstRise = 0;
        for (int block = 0; block < 50; block++)
        {
            for (int i = 0; i < 20; i++) car.Step(0.001f, default);
            double energy = car.MechanicalEnergyJoules();
            worstRise = Math.Max(worstRise, energy - previous);
            previous = energy;
        }
        Assert.True(worstRise < 2.0, $"l'énergie a augmenté de {worstRise:F2} J entre deux blocs de 20 pas");
    }

    [Fact(DisplayName = "souplesses : sans les clés, aucun état de souplesse n'est touché")]
    public void WithoutTheKeys_NoSoftnessState()
    {
        VehicleSimulator car = Settled(Specs(RemoveSouplesses), 1f);
        Velocity(car) += new Vector3(0, 0, -0.3f);
        for (int i = 0; i < 500; i++) car.Step(0.001f, default);
        Assert.All(car.ModelState.SoftnessState, value => Assert.Equal(0f, value));
    }

    [Fact(DisplayName = "souplesses : l'instantané restaure le frottement et la torsion, bit pour bit")]
    public void Snapshot_RestoresFrictionAndTorsion()
    {
        VehicleSpecs specs = Specs();
        VehicleSimulator a = Settled(specs, 1f);
        Velocity(a) += new Vector3(0, 0.2f, -0.3f);
        for (int i = 0; i < 300; i++) a.Step(0.001f, default);
        byte[] saved = new byte[a.StateSizeBytes];
        a.SaveState(saved);
        for (int i = 0; i < 300; i++) a.Step(0.001f, default);
        var b = new VehicleSimulator(new SimulationSetup(specs, new Flat()));
        b.LoadState(saved);
        for (int i = 0; i < 300; i++) b.Step(0.001f, default);
        Assert.Equal(a.ModelState.SoftnessState, b.ModelState.SoftnessState);
        Assert.Equal(Position(a), Position(b));
        Assert.Contains(a.ModelState.SoftnessState, value => value != 0f);
    }

    [Fact(DisplayName = "torsion du châssis : un angle initial se résorbe, sans emballement")]
    public void Torsion_RelaxesAfterAKick()
    {
        VehicleSimulator car = Settled(Specs(), 1f);
        float[] state = car.ModelState.SoftnessState;
        state[4] = 0.01f;
        double peak = 0;
        for (int i = 0; i < 1000; i++)
        {
            car.Step(0.001f, default);
            peak = Math.Max(peak, Math.Abs(state[4]));
        }
        Assert.True(peak <= 0.0105, $"l'angle a dépassé son départ : {peak:G3} rad");
        Assert.True(Math.Abs(state[4]) < 1e-3f, $"torsion restante {state[4]:G3} rad après 1 s");
        Assert.True(float.IsFinite(state[5]));
    }

    [Fact(DisplayName = "torsion du châssis : valeurs hors plage refusées, part d'inertie par défaut 0,5")]
    public void Torsion_IsReadAndValidated()
    {
        ChassisTorsionSpecs torsion = Specs().ChassisTorsion!.Value;
        Assert.InRange(torsion.StiffnessNmPerDegree, 25000f, 50000f);
        Assert.Equal(0.5f, new ChassisTorsionSpecs { StiffnessNmPerDegree = 30000f }.FrontShare);
        Assert.Null(Specs(RemoveSouplesses).ChassisTorsion);
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => Specs(v =>
            v["physics"]!["chassis"] = new JsonObject { ["torsion"] = new JsonObject { ["stiffnessNmPerDegree"] = 10f } }));
        Assert.Contains("torsion", error.Message);
    }

    [Fact(DisplayName = "souplesse de train : guidée et à crémaillère, le pincement suit l'effort latéral et reste borné")]
    public void MountCompliance_WorksWithGuidedWheelsAndRack()
    {
        VehicleSpecs soft = Specs(), rigid = Specs(RemoveMountCompliance);
        DriverInputs turn = new() { SteeringWheelAngleRad = 0.6f };
        float[] toe = new float[2];
        int index = 0;
        foreach (VehicleSpecs specs in new[] { soft, rigid })
        {
            VehicleSimulator car = Settled(specs, 1f);
            Velocity(car) = new Vector3(30f, 0f, 0f);
            for (int i = 0; i < 1000; i++) car.Step(0.001f, in turn);
            float[] mount = car.ModelState.MountCompliance;
            Assert.All(mount, value => Assert.True(float.IsFinite(value)));
            Assert.InRange(MathF.Abs(mount[0]), 0f, (float)MountComplianceDynamics.MaxToe);
            toe[index++] = mount[0] + mount[3];
        }
        Assert.True(MathF.Abs(toe[0]) > 1e-5f, "la souplesse n'a produit aucun pincement sous effort latéral");
        Assert.Equal(0f, toe[1]);
    }
}
