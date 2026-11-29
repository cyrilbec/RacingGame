using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using RacingGame.Session.Replay;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Plan 14. Prompt 01 : chaîne de configuration des dégâts (manifeste, zones, mode, rejeu). Prompt 02 : énergie et écrasement
/// par zone sur une barrière droite de test. Aucun effet sur la conduite.
/// </summary>
internal static class DamageScenarios
{
    // Ordre des 12 sphères de la Porsche (contrat-specs.md).
    private static readonly DamageZone[] PorscheZones =
    [
        DamageZone.Front, DamageZone.FrontRight, DamageZone.FrontLeft, DamageZone.RearRight, DamageZone.RearLeft,
        DamageZone.Right, DamageZone.Left, DamageZone.Right, DamageZone.Left, DamageZone.Floor, DamageZone.Roof, DamageZone.Roof
    ];

    public static void PorscheSpecs(string porscheManifest)
    {
        VehicleSpecs specs = VehicleConfigLoader.LoadPackage(porscheManifest).Physics.ToVehicleSpecs();
        DamageSpecs damage = specs.Damage ?? throw Fail("la Porsche doit avoir une section physics.damage");
        Require(damage.EventGapSeconds == 0.05f, "eventGapSeconds");
        Require(damage.Zones.Count == 10 && Enum.GetValues<DamageZone>().All(z => damage.Zones.ContainsKey(DamageSpecs.ZoneName(z))),
            "les dix zones doivent être décrites");
        DamageZoneSpec front = damage.Zone(DamageZone.Front), rear = damage.Zone(DamageZone.Rear), floor = damage.Zone(DamageZone.Floor);
        Require(front is { ElasticEnergyJ: 1200, PlateauForceN: 250000, MaxCrushMeters: 0.60f }, "zone front");
        Require(rear is { ElasticEnergyJ: 1200, PlateauForceN: 220000, MaxCrushMeters: 0.50f }, "zone rear");
        Require(floor is { ElasticEnergyJ: 6000, PlateauForceN: 400000, MaxCrushMeters: 0.05f }, "zone floor");
        Require(damage.Zone(DamageZone.Roof) is { ElasticEnergyJ: 1500, PlateauForceN: 120000, MaxCrushMeters: 0.25f }, "zone roof");
        Require(damage.Wheels is { BendImpulseNs: 900, BreakImpulseNs: 2500, BendLoadN: 30000, BreakLoadN: 45000, BrokenToeRad: 0.12f,
            BurstBarPerSecond: 1.5f, MaxRackOffsetRad: 0.05f }, "section wheels");
        Require(damage.Aero is { SplitterCrushMeters: 0.10f, SplitterDetachEnergyJ: 8000, WingDetachEnergyJ: 6000,
            RearDownforceLossDetached: 0.55f, DragChangeDetached: -0.08f }, "section aero");
        Require(damage.Cooling is { RadiatorZone: DamageZone.Front, LeakCrushMeters: 0.12f, CoolantLossPerSecond: 0.01f }, "section cooling");
        Require(damage.Engine is { OverheatWaterC: 125, OverheatOilC: 155, OverrevRpm: 9700, InstantFailureRpm: 11000, TorqueLossAtFullDamage: 0.6f }, "section engine");

        ChassisCollisionSphere[] spheres = specs.ChassisCollisionSpheres!;
        Require(spheres.Length == PorscheZones.Length, "douze sphères attendues");
        for (int i = 0; i < spheres.Length; i++)
            Require(spheres[i].Zone == PorscheZones[i], $"sphère {i} : zone {spheres[i].Zone} au lieu de {PorscheZones[i]}");
        Console.WriteLine($"  Dégâts : section Porsche chargée, {damage.Zones.Count} zones, {spheres.Length} sphères attribuées");
    }

    public static void AutomaticZone(string porscheManifest)
    {
        // Sans champ damageZone, la règle automatique retrouve les zones explicites de la Porsche.
        JsonNode root = JsonNode.Parse(File.ReadAllText(porscheManifest))!;
        foreach (JsonNode? sphere in root["physics"]!["chassisCollisionSpheres"]!.AsArray())
            sphere!.AsObject().Remove("damageZone");
        VehicleSpecs specs = LoadVariant(root).ToVehicleSpecs();
        for (int i = 0; i < PorscheZones.Length; i++)
            Require(specs.ChassisCollisionSpheres![i].Zone == PorscheZones[i], $"zone automatique de la sphère {i} : {specs.ChassisCollisionSpheres[i].Zone}");

        (Vector3 Center, DamageZone Zone)[] cases =
        [
            (new(2f, 0f, .3f), DamageZone.Front), (new(2f, .5f, .3f), DamageZone.FrontLeft), (new(2f, -.5f, .3f), DamageZone.FrontRight),
            (new(-2f, 0f, .4f), DamageZone.Rear), (new(-2f, .5f, .4f), DamageZone.RearLeft), (new(-2f, -.5f, .4f), DamageZone.RearRight),
            (new(.3f, .7f, .4f), DamageZone.Left), (new(.3f, -.7f, .4f), DamageZone.Right),
            (new(0f, 0f, .3f), DamageZone.Floor), (new(0f, 0f, 1f), DamageZone.Roof)
        ];
        foreach ((Vector3 center, DamageZone zone) in cases)
            Require(DamageZoneRules.FromCenter(center) == zone, $"règle automatique en {center} : {DamageZoneRules.FromCenter(center)} au lieu de {zone}");
        Console.WriteLine($"  Dégâts : zone automatique, {cases.Length} positions et les 12 sphères de la Porsche retrouvées");
    }

    public static void NoSection(string porscheManifest, string mercedesManifest)
    {
        Require(VehicleConfigLoader.LoadPackage(mercedesManifest).Physics.ToVehicleSpecs().Damage is null, "la Mercedes ne doit pas avoir de section");
        JsonNode root = JsonNode.Parse(File.ReadAllText(porscheManifest))!;
        Require(root["physics"]!.AsObject().Remove("damage"), "la Porsche doit avoir une section à retirer");
        Require(LoadVariant(root).ToVehicleSpecs().Damage is null, "un manifeste sans section doit donner Damage == null");
        Console.WriteLine("  Dégâts : manifeste sans section, Damage == null");
    }

    public static void ReplayMode(VehicleConfiguration configuration, VehicleSpecs specs, StageSetup stage)
    {
        ReplayHeader header = new() { VehicleId = "test", StageId = "test", PhysicsHz = 400 };
        Require(header.Damage == DamageMode.Off, "le mode par défaut de l'en-tête est Off");
        foreach (DamageMode mode in Enum.GetValues<DamageMode>())
        {
            ReplayFile read = RoundTrip(new ReplayFile(header with { Damage = mode }, default, [new DriverInputs { Throttle = .5f }]));
            Require(read.Header.Damage == mode && read.Header.FormatVersion == 3, $"mode {mode} perdu à l'aller-retour");
        }

        // Une version 2 est refusée avec le message de régénération.
        using MemoryStream stream = new();
        new ReplayFile(header, default, []).Write(stream);
        byte[] bytes = stream.ToArray();
        BitConverter.TryWriteBytes(bytes.AsSpan(4), (ushort)2);
        try { ReplayFile.Read(new MemoryStream(bytes)); Require(false, "une version 2 doit être refusée"); }
        catch (InvalidDataException e) { Require(e.Message.Contains("Régénérez", StringComparison.Ordinal), "message de régénération"); }

        // Le mode du rejeu fait foi pour le solveur ; sans rejeu, celui de la demande.
        DamageMode seen = DamageMode.Off;
        SessionCompositionRequest request = new(configuration, specs, stage, new SimulationRate(400),
            SimulationFactory: setup => { seen = setup.Damage; return new VehicleSimulator(setup); });
        ReplayFile full = RoundTrip(new ReplayFile(header with { Damage = DamageMode.Full }, default, [new DriverInputs()]));
        SessionComposer.Compose(request with { Replay = full });
        Require(seen == DamageMode.Full, "le mode du rejeu doit atteindre le solveur");
        SessionComposer.Compose(request);
        Require(seen == DamageMode.Off, "sans rejeu, le mode par défaut est Off");
        SessionComposer.Compose(request with { Damage = DamageMode.VisualOnly });
        Require(seen == DamageMode.VisualOnly, "sans rejeu, le mode de la demande atteint le solveur");
        Console.WriteLine("  Dégâts : mode du rejeu v3 aller-retour, version 2 refusée, mode transmis au solveur");
    }

    // ---- prompt 02 : énergie et écrasement -------------------------------------------------------------------------

    private const float Hz = 1000f;
    private static readonly DamageZone[] AllZones = Enum.GetValues<DamageZone>();

    private sealed record Impact(float SpeedKph, float YawRad, float HeadingRad, Vector2 WallPoint, Vector2 WallNormal, float Seconds);

    private sealed class FlatGround : ITrackQuery
    {
        public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
        {
            sample = new TrackSurfaceSample { Normal = Vector3.UnitZ, GripScale = 1f, Surface = SurfaceType.TarmacDry, MaterialId = SurfaceMaterialId.Asphalt };
            return true;
        }
    }

    /// <summary>Barrière droite et infinie : le demi-espace libre est du côté de la normale.</summary>
    private sealed class StraightBarrier(Vector2 point, Vector2 normal) : ITrackCollisionQuery
    {
        public bool TryQueryCollision(in Vector3 p, float radius, out TrackCollisionSample sample)
        {
            sample = new TrackCollisionSample
            {
                Normal = new Vector3(normal, 0f), PenetrationMeters = radius - Vector2.Dot(new Vector2(p.X, p.Y) - point, normal),
                Friction = .5f, Restitution = .07f
            };
            return sample.PenetrationMeters > 0;
        }
    }

    private static VehicleSimulator Launch(VehicleSpecs specs, DamageMode mode, Impact impact, out VehicleFrame frame)
    {
        VehicleSimulator solver = new(new SimulationSetup(specs, new FlatGround(), new StraightBarrier(impact.WallPoint, impact.WallNormal), Damage: mode));
        float sag = float.Lerp(specs.EstimateStaticRideHeight(false).RideHeightLossMeters,
            specs.EstimateStaticRideHeight(true).RideHeightLossMeters, specs.FrontWeightDistribution);
        frame = solver.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - sag),
            Quaternion.CreateFromAxisAngle(Vector3.UnitZ, impact.YawRad)));
        float speed = impact.SpeedKph / 3.6f;
        Vector3 velocity = new(MathF.Cos(impact.HeadingRad) * speed, MathF.Sin(impact.HeadingRad) * speed, 0f);
        SolverFingerprintScenarios.Launch(solver, specs, velocity, new Vector3(MathF.Cos(impact.YawRad), MathF.Sin(impact.YawRad), 0f));
        return solver;
    }

    /// <summary>Un choc, du lancement à la fin de <see cref="Impact.Seconds"/> : état de dégâts final (null si non publié) et empreinte de la trajectoire.</summary>
    private static (DamageState? State, string Trajectory) Crash(VehicleSpecs specs, DamageMode mode, Impact impact)
    {
        VehicleSimulator solver = Launch(specs, mode, impact, out VehicleFrame frame);
        using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        float[] bits = new float[13];
        for (int i = 0; i < (int)(impact.Seconds * Hz); i++)
        {
            frame = solver.Step(1f / Hz, new DriverInputs());
            VehicleState s = frame.State;
            bits[0] = s.PositionMeters.X; bits[1] = s.PositionMeters.Y; bits[2] = s.PositionMeters.Z;
            bits[3] = s.Orientation.X; bits[4] = s.Orientation.Y; bits[5] = s.Orientation.Z; bits[6] = s.Orientation.W;
            bits[7] = s.LinearVelocityMps.X; bits[8] = s.LinearVelocityMps.Y; bits[9] = s.LinearVelocityMps.Z;
            bits[10] = s.AngularVelocityRadPerSec.X; bits[11] = s.AngularVelocityRadPerSec.Y; bits[12] = s.AngularVelocityRadPerSec.Z;
            hash.AppendData(MemoryMarshal.AsBytes(bits.AsSpan()));
        }
        return (frame.Presentation.Damage, Convert.ToHexString(hash.GetHashAndReset()));
    }

    private static Impact Frontal(float kph) =>
        new(kph, 0f, 0f, new Vector2(2.32f + .4f + .05f * kph / 3.6f, 0f), new Vector2(-1f, 0f), 2f);

    private static float Sum(in DamageZoneValues values)
    {
        float total = 0;
        for (int i = 0; i < DamageZoneValues.Length; i++) total += values[i];
        return total;
    }

    private static DamageZone Dominant(in DamageZoneValues values)
    {
        int best = 0;
        for (int i = 1; i < DamageZoneValues.Length; i++) if (values[i] > values[best]) best = i;
        return (DamageZone)best;
    }

    private static string Describe(DamageState d)
    {
        string zones = string.Join(" ", AllZones.Where(z => d.CrushMeters[(int)z] > 0).Select(z => $"{z}={d.CrushMeters[(int)z] * 100:F1}cm"));
        return $"{d.TotalAbsorbedEnergyJ:F0} J, {d.EventCount} événement(s), {(zones.Length == 0 ? "aucun écrasement" : zones)}";
    }

    public static void FrontalImpacts(VehicleSpecs specs)
    {
        DamageSpecs damage = specs.Damage!;
        float previousCrush = -1f;
        foreach (float kph in new[] { 5f, 30f, 60f, 100f })
        {
            DamageState state = Crash(specs, DamageMode.Full, Frontal(kph)).State ?? throw Fail("l'état doit être publié en Full");
            float kinetic = .5f * specs.MassKg * MathF.Pow(kph / 3.6f, 2);
            float crush = Sum(state.CrushMeters);
            Console.WriteLine($"  Dégâts : choc frontal à {kph:F0} km/h : {Describe(state)} (énergie cinétique {kinetic:F0} J, masse {specs.MassKg:F0} kg)");
            Require(state.TotalAbsorbedEnergyJ <= kinetic, $"{kph} km/h : énergie dissipée {state.TotalAbsorbedEnergyJ:F0} J au-delà de l'énergie cinétique {kinetic:F0} J");
            foreach (DamageZone zone in AllZones)
                Require(state.CrushMeters[(int)zone] <= damage.Zone(zone).MaxCrushMeters, $"{kph} km/h : écrasement de {zone} au-delà de sa borne");
            // L'énergie cinétique à 5 km/h (1,25 kJ) est au niveau du seuil élastique initial de l'avant (1,2 kJ) : quelques joules
            // de plus donnent moins d'un millimètre. Le seuil est calibré au prompt 03.
            if (kph == 5f)
                Require(crush < .001f, $"5 km/h : écrasement négligeable attendu ({Describe(state)})");
            else
                Require(crush > previousCrush, $"{kph} km/h : l'écrasement ({crush:F3} m) doit dépasser celui du choc précédent ({previousCrush:F3} m)");
            previousCrush = crush;
        }
        Console.WriteLine("  Dégâts : choc frontal, écrasement négligeable (< 1 mm) à 5 km/h puis croissant, borné, énergie dissipée sous l'énergie cinétique");
    }

    public static void SlideAndCorner(VehicleSpecs specs)
    {
        // Glissade de 2 s à 60 km/h et 5° le long d'un mur à gauche, contre le choc perpendiculaire à la même vitesse.
        const float yaw = 5f * MathF.PI / 180f;
        Impact slide = new(60f, yaw, yaw, new Vector2(0f, 1.35f), new Vector2(0f, -1f), 2.6f);
        Impact side = new(60f, 0f, MathF.PI / 2f, new Vector2(0f, 1.35f), new Vector2(0f, -1f), 2f);
        DamageState glissade = Crash(specs, DamageMode.Full, slide).State!.Value, perpendicular = Crash(specs, DamageMode.Full, side).State!.Value;
        Console.WriteLine($"  Dégâts : glissade de 2 s : {Describe(glissade)}");
        Console.WriteLine($"  Dégâts : choc latéral perpendiculaire : {Describe(perpendicular)}");
        Require(Sum(perpendicular.CrushMeters) > 0, "le choc perpendiculaire doit écraser la caisse");
        Require(Sum(glissade.CrushMeters) < .25f * Sum(perpendicular.CrushMeters),
            $"écrasement de la glissade {Sum(glissade.CrushMeters):F3} m, pas faible devant le choc perpendiculaire {Sum(perpendicular.CrushMeters):F3} m");

        // Coin avant gauche : caisse tournée vers la droite de la marche, l'avant gauche touche le premier.
        float cornerYaw = -20f * MathF.PI / 180f;
        Impact corner = new(60f, cornerYaw, 0f, new Vector2(2.32f + .4f + .05f * 60f / 3.6f, 0f), new Vector2(-1f, 0f), 2f);
        DamageState coin = Crash(specs, DamageMode.Full, corner).State!.Value;
        Console.WriteLine($"  Dégâts : choc de coin avant gauche : {Describe(coin)}");
        Require(Dominant(coin.LastEventEnergyJ) == DamageZone.FrontLeft,
            $"zone majoritaire {Dominant(coin.LastEventEnergyJ)} au lieu de FrontLeft");
        Console.WriteLine("  Dégâts : glissade peu écrasante devant le choc perpendiculaire, coin avant gauche majoritaire");
    }

    public static void ModesAndAllocation(VehicleSpecs specs)
    {
        Impact impact = Frontal(60f);
        (DamageState? offState, string offTrajectory) = Crash(specs, DamageMode.Off, impact);
        (DamageState? visual, string visualTrajectory) = Crash(specs, DamageMode.VisualOnly, impact);
        (DamageState? full, string fullTrajectory) = Crash(specs, DamageMode.Full, impact);
        Require(offState is null, "Off ne publie aucun état de dégâts");
        Require(visual is not null && full is not null, "VisualOnly et Full publient l'état");
        Require(offTrajectory == visualTrajectory, "VisualOnly doit suivre la trajectoire de Off au bit près");
        Require(fullTrajectory == offTrajectory, "Full n'a encore aucun effet : trajectoire de Off attendue");
        Require(Sum(visual!.Value.CrushMeters) == Sum(full!.Value.CrushMeters), "VisualOnly et Full calculent les mêmes dégâts");
        VehicleSpecs without = specs;
        without.Damage = null;
        Require(Crash(without, DamageMode.Full, impact).State is null, "sans section physics.damage, aucun état n'est publié");

        // Reset : retour à l'état intact.
        VehicleSimulator solver = Launch(specs, DamageMode.Full, impact, out _);
        for (int i = 0; i < 1500; i++) solver.Step(1f / Hz);
        Require(Sum(solver.ReadSnapshot().Damage.CrushMeters) > 0, "le choc doit écraser avant le reset");
        VehicleFrame reset = solver.Reset(new VehicleSpawn(new Vector3(0f, 0f, 1f), Quaternion.Identity));
        DamageState intact = reset.Presentation.Damage!.Value;
        Require(Sum(intact.CrushMeters) == 0 && Sum(intact.LastEventEnergyJ) == 0 && intact.TotalAbsorbedEnergyJ == 0 && intact.EventCount == 0 &&
            intact.FrontDownforceScale == 1f && intact.RearDownforceScale == 1f && intact.DragScale == 1f &&
            intact.CoolingEfficiency01 == 1f && intact.CoolantFraction01 == 1f, "Reset doit revenir à l'état intact");

        // Zéro octet par pas en Full, après une passe de mise en route.
        Crash(specs, DamageMode.Full, impact);
        solver = Launch(specs, DamageMode.Full, impact, out _);
        DriverInputs inputs = new();
        int steps = (int)(impact.Seconds * Hz);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < steps; i++) solver.Step(1f / Hz, in inputs);
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(bytes == 0, $"{bytes} octets alloués en Full, 0 attendu");
        Console.WriteLine($"  Dégâts : Off sans état, VisualOnly et Full sur la trajectoire de Off au bit près, reset intact, {bytes} octet alloué sur {steps} pas en Full");
    }

    private static ReplayFile RoundTrip(ReplayFile file)
    {
        using MemoryStream stream = new();
        file.Write(stream);
        stream.Position = 0;
        return ReplayFile.Read(stream);
    }

    private static VehicleConfiguration LoadVariant(JsonNode root)
    {
        string path = Path.Combine(Path.GetTempPath(), $"rg-degats-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, root.ToJsonString());
            return VehicleConfigLoader.LoadPackage(path).Physics;
        }
        finally { File.Delete(path); }
    }

    private static InvalidOperationException Fail(string message) => new($"Dégâts : {message}.");

    private static void Require(bool condition, string message)
    {
        if (!condition) throw Fail(message);
    }
}
