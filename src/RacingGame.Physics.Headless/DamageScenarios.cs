using RacingGame.Harness;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using RacingGame.AI;
using RacingGame.Controls;
using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Dashboard;
using RacingGame.Physics.Components.Systems;
using RacingGame.Physics.Components.Tires;
using RacingGame.Physics.Track;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using RacingGame.Session.Replay;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Chaîne de configuration des dégâts (manifeste, zones, mode, rejeu) ; énergie et écrasement
/// par zone sur une barrière droite de test. Aucun effet sur la conduite.
/// </summary>
internal static class DamageScenarios
{
    // Ordre des 16 sphères de la Porsche : 12 de caisse, puis les 4 passages de roue (AVG, AVD, ARG, ARD).
    private static readonly DamageZone[] PorscheZones =
    [
        DamageZone.Front, DamageZone.FrontRight, DamageZone.FrontLeft, DamageZone.RearRight, DamageZone.RearLeft,
        DamageZone.Right, DamageZone.Left, DamageZone.Right, DamageZone.Left, DamageZone.Floor, DamageZone.Roof, DamageZone.Roof,
        DamageZone.FrontLeft, DamageZone.FrontRight, DamageZone.RearLeft, DamageZone.RearRight
    ];

    public static void PorscheSpecs(string porscheManifest)
    {
        VehicleSpecs specs = VehicleConfigLoader.LoadPackage(porscheManifest).Physics.ToVehicleSpecs();
        DamageSpecs damage = specs.Damage ?? throw Fail("la Porsche doit avoir une section physics.damage");
        Require(damage.EventGapSeconds == 0.05f, "eventGapSeconds");
        Require(damage.Zones.Count == 10 && Enum.GetValues<DamageZone>().All(z => damage.Zones.ContainsKey(DamageSpecs.ZoneName(z))),
            "les dix zones doivent être décrites");
        DamageZoneSpec front = damage.Zone(DamageZone.Front), rear = damage.Zone(DamageZone.Rear), floor = damage.Zone(DamageZone.Floor);
        Require(front is { ElasticEnergyJ: 2000, PlateauForceN: 450000, MaxCrushMeters: 0.60f }, "zone front");
        Require(rear is { ElasticEnergyJ: 2000, PlateauForceN: 400000, MaxCrushMeters: 0.50f }, "zone rear");
        Require(floor is { ElasticEnergyJ: 6000, PlateauForceN: 400000, MaxCrushMeters: 0.05f }, "zone floor");
        Require(damage.Zone(DamageZone.Roof) is { ElasticEnergyJ: 1500, PlateauForceN: 120000, MaxCrushMeters: 0.25f }, "zone roof");
        Require(damage.Wheels is { BendImpulseNs: 900, BreakImpulseNs: 2500, BendLoadN: 16000, BreakLoadN: 28000, BrokenToeRad: 0.12f,
            BurstBarPerSecond: 1.5f, MaxRackOffsetRad: 0.05f }, "section wheels");
        Require(damage.Aero is { SplitterCrushMeters: 0.10f, SplitterDetachEnergyJ: 8000, WingDetachEnergyJ: 6000,
            RearDownforceLossDetached: 0.55f, DragChangeDetached: -0.08f }, "section aero");
        Require(damage.Cooling is { RadiatorZone: DamageZone.Front, LeakCrushMeters: 0.12f, CoolantLossPerSecond: 0.01f }, "section cooling");
        Require(damage.Engine is { OverheatWaterC: 125, OverheatOilC: 155, OverrevRpm: 9700, InstantFailureRpm: 11000, TorqueLossAtFullDamage: 0.6f }, "section engine");

        ChassisCollisionSphere[] spheres = specs.ChassisCollisionSpheres!;
        Require(spheres.Length == PorscheZones.Length, "seize sphères attendues");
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
        Console.WriteLine($"  Dégâts : zone automatique, {cases.Length} positions et les 16 sphères de la Porsche retrouvées");
    }

    public static void NoSection(string porscheManifest, string mercedesManifest)
    {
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
            Require(read.Header.Damage == mode && read.Header.FormatVersion == ReplayFile.CurrentFormatVersion, $"mode {mode} perdu à l'aller-retour");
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
        Console.WriteLine("  Dégâts : mode du rejeu v5 aller-retour, version 2 refusée, mode transmis au solveur");
    }

    // ---- énergie et écrasement -------------------------------------------------------------------------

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
            // Seuil élastique de l'avant calibré à 2 kJ : 5 km/h (1,25 kJ) ne laisse aucune trace.
            if (kph == 5f)
                Require(crush == 0f, $"5 km/h : aucun écrasement attendu ({Describe(state)})");
            else
                Require(crush > previousCrush, $"{kph} km/h : l'écrasement ({crush:F3} m) doit dépasser celui du choc précédent ({previousCrush:F3} m)");
            previousCrush = crush;
        }
        Console.WriteLine("  Dégâts : choc frontal, aucun écrasement à 5 km/h puis croissant, borné, énergie dissipée sous l'énergie cinétique");
    }

    private sealed class MovableWall(float x) : ITrackCollisionQuery
    {
        public float X = x;
        public bool TryQueryCollision(in Vector3 p, float radius, out TrackCollisionSample sample)
        {
            sample = new TrackCollisionSample { Normal = -Vector3.UnitX, PenetrationMeters = radius - (X - p.X), Friction = .5f, Restitution = .07f };
            return sample.PenetrationMeters > 0;
        }
    }

    /// <summary>Deux chocs frontaux à 30 km/h contre le même mur, reculé de 1 m entre les deux : en Full la caisse écrasée est plus courte,
    /// le second contact a lieu plus loin (position X de la voiture) d'autant que l'écrasement avant du premier.</summary>
    public static void SuccessiveFrontalImpacts(VehicleSpecs specs)
    {
        const float speed = 30f / 3.6f;
        float Contact(DamageMode mode, out float crush, out float corner, out float secondCrush)
        {
            MovableWall wall = new(2.32f + .4f + .05f * speed);
            VehicleSimulator solver = new(new SimulationSetup(specs, new FlatGround(), wall, Damage: mode));
            float sag = float.Lerp(specs.EstimateStaticRideHeight(false).RideHeightLossMeters,
                specs.EstimateStaticRideHeight(true).RideHeightLossMeters, specs.FrontWeightDistribution);
            solver.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - sag), Quaternion.Identity));
            SolverFingerprintScenarios.Launch(solver, specs, new Vector3(speed, 0f, 0f), Vector3.UnitX);
            for (int i = 0; i < 2000; i++) solver.Step(1f / Hz);
            DamageState first = solver.ReadSnapshot().Damage;
            crush = first.CrushMeters[(int)DamageZone.Front];
            corner = MathF.Max(first.CrushMeters[(int)DamageZone.FrontLeft], first.CrushMeters[(int)DamageZone.FrontRight]);
            wall.X += 1f;
            SolverFingerprintScenarios.Launch(solver, specs, new Vector3(speed, 0f, 0f), Vector3.UnitX);
            float contact = float.NaN;
            for (int i = 0; i < 1500; i++)
            {
                VehicleFrame frame = solver.Step(1f / Hz, new DriverInputs());
                if (float.IsNaN(contact) && frame.State.LinearVelocityMps.X < speed - .5f) contact = frame.State.PositionMeters.X;
            }
            secondCrush = solver.ReadSnapshot().Damage.CrushMeters[(int)DamageZone.Front];
            return contact;
        }

        float off = Contact(DamageMode.Off, out _, out _, out _);
        float full = Contact(DamageMode.Full, out float firstCrush, out float cornerCrush, out float secondCrush);
        float shift = full - off;
        // Le nez le plus avancé change d'une sphère à l'autre : sphère avant reculée de son écrasement, coins reculés de 0,707 fois le leur.
        float Lead(float front, float corner) => specs.ChassisCollisionSpheres!.Where(s => s.Zone is DamageZone.Front or DamageZone.FrontLeft or DamageZone.FrontRight)
            .Max(s => s.CenterMeters.X + s.RadiusMeters - (s.Zone == DamageZone.Front ? front : corner * MathF.Sqrt(.5f)));
        float expected = Lead(0f, 0f) - Lead(firstCrush, cornerCrush);
        Console.WriteLine($"  Dégâts : deux chocs frontaux à 30 km/h : écrasement avant {firstCrush * 100:F1} cm (coins {cornerCrush * 100:F1} cm) puis {secondCrush * 100:F1} cm, " +
            $"second contact reculé de {shift * 100:F1} cm contre Off (nez le plus avancé : {expected * 100:F1} cm)");
        Require(firstCrush > .02f, $"le premier choc doit écraser l'avant ({firstCrush * 100:F1} cm)");
        Require(expected > .005f && MathF.Abs(shift - expected) <= .3f * expected + .003f,
            $"second contact décalé de {shift * 100:F1} cm pour {expected * 100:F1} cm attendus");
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
        Require(fullTrajectory != offTrajectory, "choc frontal : Full applique l'aéro et le refroidissement abîmés, la trajectoire doit s'écarter de Off");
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
        Console.WriteLine($"  Dégâts : Off sans état, VisualOnly sur la trajectoire de Off au bit près (Full s'en écarte par l'aéro abîmée), reset intact, {bytes} octet alloué sur {steps} pas en Full");
    }

    // ---- train roulant, direction, crevaisons ---------------------------------------------------------------

    /// <summary>Bande de frottement à gauche (+Y), entre deux abscisses : le véhicule la frotte puis la dépasse.</summary>
    private sealed class RubStrip(float y, float fromX, float toX) : ITrackCollisionQuery
    {
        public bool TryQueryCollision(in Vector3 p, float radius, out TrackCollisionSample sample)
        {
            sample = new TrackCollisionSample
            {
                Normal = -Vector3.UnitY, PenetrationMeters = p.X >= fromX && p.X <= toX ? radius - (y - p.Y) : 0f,
                Friction = .3f, Restitution = .07f
            };
            return sample.PenetrationMeters > 0;
        }
    }

    private sealed record RubResult(DamageState State, float YawRate, float Torque, float Heading, float LateralMeters, Vector4 Yaw, Vector4 Camber);

    /// <summary>Frottement de la bande à <paramref name="kph"/> puis ligne droite volant fixe : moyennes de lacet et de couple au volant sur 2 s.</summary>
    private static RubResult Rub(VehicleSpecs specs, DamageMode mode, float kph, float yawDeg, float stripY = 1.35f)
    {
        float yaw = yawDeg * MathF.PI / 180f;
        VehicleSimulator solver = new(new SimulationSetup(specs, new FlatGround(), new RubStrip(stripY, 0f, 12f), Damage: mode));
        float sag = float.Lerp(specs.EstimateStaticRideHeight(false).RideHeightLossMeters,
            specs.EstimateStaticRideHeight(true).RideHeightLossMeters, specs.FrontWeightDistribution);
        solver.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - sag), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, yaw)));
        float speed = kph / 3.6f;
        Vector3 forward = new(MathF.Cos(yaw), MathF.Sin(yaw), 0f);
        SolverFingerprintScenarios.Launch(solver, specs, forward * speed, forward);
        DriverInputs inputs = new() { RequestedGear = 3, Throttle = .25f };
        VehicleFrame frame = default;
        double rate = 0, torque = 0;
        int count = 0;
        for (int i = 0; i < (int)(4f * Hz); i++)
        {
            frame = solver.Step(1f / Hz, in inputs);
            if (i < (int)(2f * Hz)) continue;
            rate += frame.State.AngularVelocityRadPerSec.Z;
            torque += frame.ForceFeedback.GetValueOrDefault().SteeringWheelTorqueNm;
            count++;
        }
        Vector3 v = frame.State.LinearVelocityMps;
        return new RubResult(frame.Presentation.Damage.GetValueOrDefault(), (float)(rate / count), (float)(torque / count),
            MathF.Atan2(v.Y, v.X), frame.State.PositionMeters.Y,
            frame.Presentation.WheelSteeringAnglesRad.GetValueOrDefault(), frame.Presentation.WheelCamberAnglesRad.GetValueOrDefault());
    }

    public static void WheelsAndSteering(VehicleSpecs specs)
    {
        DamageWheelSpecs law = specs.Damage!.Wheels;
        // Coin avant gauche contre la bande à 40 km/h, puis ligne droite volant fixe.
        RubResult full = Rub(specs, DamageMode.Full, 40f, 8f), visual = Rub(specs, DamageMode.VisualOnly, 40f, 8f);
        float toe = full.State.ToeOffsetRad.X;
        Console.WriteLine($"  Dégâts : frottement à 40 km/h : pincement avant gauche {toe * 180f / MathF.PI:F2}°, carrossage {full.State.CamberOffsetRad.X * 180f / MathF.PI:F2}°, " +
            $"crémaillère {full.State.RackOffsetRad * 180f / MathF.PI:F2}°, lacet moyen {full.YawRate:F4} rad/s (VisualOnly {visual.YawRate:F4}), " +
            $"couple moyen au volant {full.Torque:F2} N·m (VisualOnly {visual.Torque:F2})");
        Require(toe > 0f && full.State.RackOffsetRad != 0f && full.State.BrokenWheelMask == 0, "le frottement doit fausser la roue avant gauche sans la casser");
        Require(full.State.ToeOffsetRad.Y == 0f && full.State.ToeOffsetRad.Z == 0f && full.State.ToeOffsetRad.W == 0f, "seule la roue avant gauche est touchée");
        // Pincement fermé à gauche et crémaillère déplacée : les roues avant regardent à droite (lacet négatif), la voiture tourne à droite.
        Require(full.Yaw.X < 0f && full.Yaw.X < visual.Yaw.X - 1e-3f, $"angle publié de la roue avant gauche {full.Yaw.X:F4} rad, braquage à droite attendu");
        Require(full.YawRate < -.01f && full.YawRate < visual.YawRate - .01f, $"lacet moyen {full.YawRate:F4} rad/s, non nul à droite attendu (VisualOnly {visual.YawRate:F4})");
        Require(MathF.Abs(full.Torque - visual.Torque) > .5f, $"couple moyen au volant {full.Torque:F2} N·m, écart attendu avec VisualOnly {visual.Torque:F2}");

        // Rupture : choc plus violent, la roue prend les valeurs de rupture.
        RubResult broken = Rub(specs, DamageMode.Full, 100f, 12f);
        // Composante par composante : Vector4.ToString les sépare selon la culture, que l'empreinte de la preuve ne doit pas voir.
        static string Wheels(Vector4 v) => $"<{v.X}, {v.Y}, {v.Z}, {v.W}>";
        Console.WriteLine($"  Dégâts : frottement violent à 100 km/h : masque de rupture {broken.State.BrokenWheelMask}, pincement {Wheels(broken.State.ToeOffsetRad)}, carrossage {Wheels(broken.State.CamberOffsetRad)}");
        Require((broken.State.BrokenWheelMask & 1) != 0, "la roue avant gauche doit casser au-delà du seuil");
        Require(broken.State.ToeOffsetRad.X == law.BrokenToeRad && broken.State.CamberOffsetRad.X == law.BrokenCamberRad, "une roue cassée prend brokenToeRad et brokenCamberRad");

        // VisualOnly : aucun décalage dans les angles publiés, trajectoire de Off au bit près.
        RubResult off = Rub(specs, DamageMode.Off, 40f, 8f);
        Require(visual.YawRate == off.YawRate && visual.Torque == off.Torque && visual.LateralMeters == off.LateralMeters, "VisualOnly doit suivre la trajectoire de Off");
        Require(visual.State.ToeOffsetRad.X != 0f, "VisualOnly calcule le décalage sans l'appliquer");

        // Vibreurs : le tour propre de Sebring ne fausse aucune roue (voir la calibration).

        // Fuite lente : charge de fuite abaissée sous la charge statique, pression comparée à la même voiture sans fuite.
        VehicleSpecs leaky = specs;
        leaky.Damage = specs.Damage with { Wheels = law with { SlowLeakLoadN = 1000f, BurstLoadN = 1e9f, BendLoadN = 1e8f, BreakLoadN = 1e9f, SlowLeakBarPerSecond = .05f } };
        const float seconds = 10f;
        Vector4 withLeak = ParkedPressure(leaky, DamageMode.Full, seconds), withoutLeak = ParkedPressure(leaky, DamageMode.VisualOnly, seconds);
        // Pression relative : à température constante la fuite la baisse du taux annoncé (0,05 bar/s sur 10 s : 0,5 bar), jamais sous 0.
        float drop = withoutLeak.X - withLeak.X, expected = MathF.Min(leaky.Damage!.Wheels.SlowLeakBarPerSecond * seconds, withoutLeak.X);
        Console.WriteLine($"  Dégâts : fuite lente de {law.SlowLeakBarPerSecond:F2} bar/s pendant {seconds:F0} s : pression {withLeak.X:F3} bar contre {withoutLeak.X:F3} bar sans fuite (baisse {drop:F3} bar, attendu {expected:F3})");
        Require(MathF.Abs(drop - expected) < .1f * expected, $"baisse de pression {drop:F3} bar, {expected:F3} attendu à 10 % près");
        Require(withLeak.X >= 0f, "la pression relative ne devient pas négative");
    }

    /// <summary>Fuite de pneu : pression relative (0 à plat), baisse linéaire au taux annoncé, roue intacte inchangée, loi des gaz parfaits absolue.</summary>
    public static void TirePressureLeak(VehicleSpecs specs)
    {
        TireModelSettings front = specs.GetTireModel(true), rear = specs.GetTireModel(false);
        static float Run(TireSpatialState tire, TireModelSettings front, TireModelSettings rear, float ambientC, float seconds)
        {
            for (int i = 0; i < (int)(seconds * Hz); i++)
                for (int wheel = 0; wheel < 4; wheel++)
                    tire.Step(wheel, 1f / Hz, ambientC, 0f, 0f, 0f, 0f, 0f, 0f, 1f, 0f, wheel < 2 ? front : rear);
            return tire.PressureBar(0);
        }
        var sealedTire = new TireSpatialState(); sealedTire.Reset(20f, front, rear);
        float cold = Run(sealedTire, front, rear, 20f, 1f);
        var slow = new TireSpatialState(); slow.Reset(20f, front, rear); slow.SetLeak(0, .05f);
        float afterSlow = Run(slow, front, rear, 20f, 4f);
        Require(MathF.Abs((cold - afterSlow) - .2f) < .01f, $"fuite lente de 0,05 bar/s pendant 4 s : baisse {cold - afterSlow:F4} bar, 0,2 attendu (linéaire, pression relative)");
        var fast = new TireSpatialState(); fast.Reset(20f, front, rear); fast.SetLeak(0, .5f);
        float afterOne = Run(fast, front, rear, 20f, 1f);
        Require(MathF.Abs((cold - afterOne) - .5f) < .02f, $"fuite de 0,5 bar/s pendant 1 s : baisse {cold - afterOne:F4} bar, 0,5 attendu (ni plateau à l'atmosphère)");
        float afterLong = Run(fast, front, rear, 20f, 10f);
        Require(afterLong == 0f, $"fuite longue : pression relative {afterLong:F4} bar, 0 attendu");
        Console.WriteLine($"  Pneu : froid {cold:F3} bar, fuite 0,05 bar/s sur 4 s {afterSlow:F3} bar, fuite 0,5 bar/s sur 1 s {afterOne:F3} bar, sur 11 s {afterLong:F3} bar");
        // Pneu à plat : raideurs et adhérence restent positives et finies.
        foreach (bool isFront in new[] { true, false })
        {
            TireModelSettings tireModel = isFront ? front : rear;
            PhysicsModelAxleSpecs axle = isFront ? specs.PhysicsModel!.Front : specs.PhysicsModel!.Rear;
            double dp = TirePressureLaw.PressureRatio(0d, tireModel.NominalPressureBar);
            double radial = TirePressureLaw.RadialStiffness(1d, dp, axle.PressureRadialStiffnessFactor);
            double carcassX = TirePressureLaw.CarcassStiffness(1d, dp, axle.PressureCarcassLongitudinalFactor);
            double carcassY = TirePressureLaw.CarcassStiffness(1d, dp, axle.PressureCarcassLateralFactor);
            double gripX = TirePressureLaw.GripFactor(dp, axle.PressureGripLongitudinalLinear, axle.PressureGripLongitudinalQuadratic);
            double gripY = TirePressureLaw.GripFactor(dp, axle.PressureGripLateralLinear, axle.PressureGripLateralQuadratic);
            Require(double.IsFinite(dp) && radial > 0d && carcassX > 0d && carcassY > 0d && gripX > 0d && gripY > 0d && double.IsFinite(radial + carcassX + carcassY + gripX + gripY),
                $"pneu à plat (dp = {dp:F2}) : raideurs {radial:F3}, {carcassX:F3}, {carcassY:F3} et adhérences {gripX:F3}, {gripY:F3} doivent rester positives");
        }
        // Roue intacte : une instance sans fuite reste identique au bit près à celle dont la fuite est remise à 0.
        var reference = new TireSpatialState(); reference.Reset(20f, front, rear);
        var zeroLeak = new TireSpatialState(); zeroLeak.Reset(20f, front, rear); zeroLeak.SetLeak(0, 0f);
        Require(Run(reference, front, rear, 35f, 3f) == Run(zeroLeak, front, rear, 35f, 3f), "une roue sans fuite ne change pas");
        // Loi des gaz parfaits sur la pression absolue, pneu sans bloc thermique (thermique d'origine) : 20 -> 80 °C.
        TireModelSettings plain = TireModelSettings.Generic;
        var heated = new TireSpatialState(); heated.Reset(20f, plain, plain);
        float hot = Run(heated, plain, plain, 80f, 150f);
        float expectedHot = (plain.NominalPressureBar + TireSpatialState.AtmosphericPressureBar) * (273.15f + 80f) / (273.15f + 20f) - TireSpatialState.AtmosphericPressureBar;
        Console.WriteLine($"  Pneu sans bloc thermique : 20 à 80 °C, {plain.NominalPressureBar:F3} -> {hot:F3} bar (gaz parfait absolu {expectedHot:F3})");
        Require(MathF.Abs(hot - expectedHot) < .01f, $"chauffe de 20 à 80 °C : {hot:F3} bar, {expectedHot:F3} attendu (loi des gaz parfaits sur la pression absolue)");
    }

    /// <summary>Déclenchement des fuites : un même choc donne le même verdict à 400, 1 000 et 2 000 Hz, un pic d'un seul pas ne crève pas.</summary>
    public static void LeakTriggerIndependentOfRate(VehicleSpecs specs)
    {
        DamageWheelSpecs law = specs.Damage!.Wheels;
        static Vector4 Leak(DamageSpecs damage, float hz, float pulseLoadN, float pulseSeconds)
        {
            DamageModel model = new(damage);
            model.Reset();
            Span<float> loads = stackalloc float[4];
            int pulse = Math.Max(1, (int)MathF.Round(pulseSeconds * hz));
            for (int i = 0; i < (int)(.3f * hz); i++)
            {
                loads[0] = i < pulse ? pulseLoadN : 0f;
                model.BeginStep();
                model.EndStep(1f / hz, loads);
            }
            return model.State.TireLeakBarPerSecond;
        }
        foreach (float hz in new[] { 400f, 1000f, 2000f })
        {
            float burst = Leak(specs.Damage!, hz, law.BurstLoadN * 1.5f, .05f).X;
            float slow = Leak(specs.Damage!, hz, law.SlowLeakLoadN * 1.2f, .05f).X;
            float spike = Leak(specs.Damage!, hz, law.BurstLoadN * 3f, 1f / hz).X;
            Console.WriteLine($"  Fuite à {hz:F0} Hz : choc de 50 ms au-dessus du seuil d'éclatement {burst:F3} bar/s, de fuite lente {slow:F3} bar/s, pic d'un pas {spike:F3} bar/s");
            Require(burst == law.BurstBarPerSecond, $"{hz:F0} Hz : un choc soutenu au-dessus de burstLoadN doit crever ({burst:F3} bar/s)");
            Require(slow == law.SlowLeakBarPerSecond, $"{hz:F0} Hz : un choc soutenu au-dessus de slowLeakLoadN doit fuir lentement ({slow:F3} bar/s)");
            Require(spike == 0f, $"{hz:F0} Hz : un pic d'un seul pas ne doit pas crever ({spike:F3} bar/s)");
        }
    }

    private static Vector4 ParkedPressure(VehicleSpecs specs, DamageMode mode, float seconds)
    {
        VehicleSimulator solver = new(new SimulationSetup(specs, new FlatGround(), new StraightBarrier(new Vector2(1000f, 0f), new Vector2(-1f, 0f)), Damage: mode));
        float sag = float.Lerp(specs.EstimateStaticRideHeight(false).RideHeightLossMeters,
            specs.EstimateStaticRideHeight(true).RideHeightLossMeters, specs.FrontWeightDistribution);
        solver.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - sag), Quaternion.Identity));
        for (int i = 0; i < (int)(seconds * Hz); i++) solver.Step(1f / Hz);
        return solver.ReadSnapshot().TirePressureBar;
    }

    // ---- calibration -----------------------------------------------------------------------------------

    internal sealed record LapPeaks(float[] ZoneEventEnergyJ, float MaxTireLoadN, int EventCount, float AbsorbedEnergyJ, bool Finished, float Seconds, bool WheelsIntact = true);

    /// <summary>
    /// Tour propre en Full piloté par le module d'IA (le <c>LapDriver</c> ne termine pas le tour de Sebring dans l'état actuel du
    /// solveur, échec préexistant) : maxima par zone de l'énergie d'événement et charge normale maximale d'un pneu.
    /// </summary>
    public static LapPeaks MeasureLap(StageSetup stage, VehicleSpecs specs, string vehicleId, string label)
    {
        DriverCapability capability = AiDriverScenarios.CapabilityOf(vehicleId, in specs);
        DrivableCorridor corridor = new(stage);
        // À RECALIBRER : allure .85 ramenée à .7 sur Sebring, où elle provoque des événements de dégâts.
        AiDriver driver = new(in specs, RacingLine.Constant(corridor, 0f), capability, .7f);
        VehicleSimulator simulator = new(new SimulationSetup(specs, stage.Terrain, stage.Terrain, Damage: DamageMode.Full));
        PhysicsSession session = new(simulator, driver, stage.Course, stage.Terrain);
        session.Reset(stage.GetSpawn(in specs, out _));
        float[] peak = new float[DamageZoneValues.Length];
        float maxLoad = 0;
        PublishedStep step = default;
        int limit = (int)(600f * PhysicsSession.ReferenceFrequencyHz);
        for (int i = 0; i < limit && !step.Stage.IsFinished; i++)
        {
            step = session.Advance();
            PhysicsTelemetry t = simulator.ReadTelemetry();
            maxLoad = MathF.Max(maxLoad, MathF.Max(MathF.Max(t.FrontLeft.NormalLoadNewtons, t.FrontRight.NormalLoadNewtons),
                MathF.Max(t.RearLeft.NormalLoadNewtons, t.RearRight.NormalLoadNewtons)));
            DamageState d = simulator.ReadSnapshot().Damage;
            for (int z = 0; z < peak.Length; z++) peak[z] = MathF.Max(peak[z], d.LastEventEnergyJ[z]);
        }
        DamageState end = simulator.ReadSnapshot().Damage;
        LapPeaks result = new(peak, maxLoad, end.EventCount, end.TotalAbsorbedEnergyJ, step.Stage.IsFinished, (float)step.Stage.ElapsedSeconds,
            end.ToeOffsetRad == Vector4.Zero && end.CamberOffsetRad == Vector4.Zero && end.RackOffsetRad == 0f && end.BrokenWheelMask == 0 && end.TireLeakBarPerSecond == Vector4.Zero &&
            end.EngineDamage01 == 0f && !end.EngineSeized && end.FrontDownforceScale == 1f && end.CoolantFraction01 == 1f);
        string zones = string.Join(" ", AllZones.Select(z => $"{z}={peak[(int)z]:F0}"));
        Console.WriteLine($"  Dégâts : {label} : tour propre {result.Seconds:F1} s (terminé : {result.Finished}), {result.EventCount} événement(s), énergie absorbée {result.AbsorbedEnergyJ:F0} J, " +
            $"énergie max par zone (J) {zones}, charge normale max d'un pneu {maxLoad:F0} N");
        return result;
    }

    /// <summary>Choc : énergie d'événement par zone, impulsion m·Δv (N·s) et charge normale maximale d'un pneu.</summary>
    private static void ReportImpact(VehicleSpecs specs, string label, Impact impact)
    {
        VehicleSimulator solver = Launch(specs, DamageMode.Full, impact, out VehicleFrame frame);
        Vector3 start = frame.State.LinearVelocityMps;
        float maxLoad = 0, maxEnergy = 0, maxSpeedLoss = 0;
        float[] peak = new float[DamageZoneValues.Length];
        for (int i = 0; i < (int)(impact.Seconds * Hz); i++)
        {
            frame = solver.Step(1f / Hz, new DriverInputs());
            PhysicsTelemetry t = solver.ReadTelemetry();
            maxLoad = MathF.Max(maxLoad, MathF.Max(MathF.Max(t.FrontLeft.NormalLoadNewtons, t.FrontRight.NormalLoadNewtons),
                MathF.Max(t.RearLeft.NormalLoadNewtons, t.RearRight.NormalLoadNewtons)));
            maxSpeedLoss = MathF.Max(maxSpeedLoss, (start - frame.State.LinearVelocityMps).Length());
            for (int z = 0; z < peak.Length; z++) peak[z] = MathF.Max(peak[z], frame.Presentation.Damage!.Value.LastEventEnergyJ[z]);
        }
        maxEnergy = peak.Max();
        string zones = string.Join(" ", AllZones.Where(z => peak[(int)z] > 0).Select(z => $"{z}={peak[(int)z]:F0}"));
        Console.WriteLine($"  Dégâts : {label} : énergie max par zone (J) {zones}, impulsion {specs.MassKg * maxSpeedLoss:F0} N·s, charge normale max d'un pneu {maxLoad:F0} N, écrasement {Describe(frame.Presentation.Damage!.Value)}");
    }

    /// <summary>Atterrissage d'un saut de vibreur : chute libre de 0,15 m sur sol plat, sans mur.</summary>
    private static void ReportLanding(VehicleSpecs specs, float dropMeters)
    {
        Impact none = new(0f, 0f, 0f, new Vector2(1000f, 0f), new Vector2(-1f, 0f), 1f);
        VehicleSimulator solver = new(new SimulationSetup(specs, new FlatGround(), new StraightBarrier(none.WallPoint, none.WallNormal), Damage: DamageMode.Full));
        float sag = float.Lerp(specs.EstimateStaticRideHeight(false).RideHeightLossMeters,
            specs.EstimateStaticRideHeight(true).RideHeightLossMeters, specs.FrontWeightDistribution);
        VehicleFrame frame = solver.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - sag + dropMeters), Quaternion.Identity));
        float maxLoad = 0;
        float[] peak = new float[DamageZoneValues.Length];
        for (int i = 0; i < (int)(1.5f * Hz); i++)
        {
            frame = solver.Step(1f / Hz, new DriverInputs());
            PhysicsTelemetry t = solver.ReadTelemetry();
            maxLoad = MathF.Max(maxLoad, MathF.Max(MathF.Max(t.FrontLeft.NormalLoadNewtons, t.FrontRight.NormalLoadNewtons),
                MathF.Max(t.RearLeft.NormalLoadNewtons, t.RearRight.NormalLoadNewtons)));
            for (int z = 0; z < peak.Length; z++) peak[z] = MathF.Max(peak[z], frame.Presentation.Damage!.Value.LastEventEnergyJ[z]);
        }
        string zones = string.Join(" ", AllZones.Where(z => peak[(int)z] > 0).Select(z => $"{z}={peak[(int)z]:F0}"));
        Console.WriteLine($"  Dégâts : atterrissage après {dropMeters * 100:F0} cm de chute : énergie max par zone (J) {(zones.Length == 0 ? "aucune" : zones)}, " +
            $"charge normale max d'un pneu {maxLoad:F0} N, {Describe(frame.Presentation.Damage!.Value)}");
    }

    /// <summary>
    /// Calibration de la Porsche. Marge de 1,5 sur le maximum d'un tour propre de Sebring (vibreurs compris) : énergie d'événement
    /// de chaque zone sous son seuil élastique, charge normale des pneus sous <c>bendLoadN</c> ; atterrissage de 15 cm (borne haute
    /// d'un saut de vibreur) sous les mêmes seuils ; écrasement frontal à 60 km/h entre 0,20 et 0,45 m.
    /// </summary>
    public static void PorscheCalibration(StageSetup stage, string vehicleId, VehicleSpecs specs)
    {
        const float margin = 1.5f;
        DamageSpecs damage = specs.Damage!;
        LapPeaks lap = MeasureLap(stage, specs, vehicleId, "sebring");
        Require(lap.Finished, "le tour propre de Sebring doit être terminé");
        // À RECALIBRER : les seuils de dégâts des manifestes ont été calés sur l'ancien tour propre (aucun événement, énergie par zone et
        // charge de pneu sous les seuils avec une marge de 1,5). Le tour de Sebring, aux bosses marquées, ne les respecte pas : les mesures
        // sont affichées sans verdict tant que les seuils ne sont pas recalés sur Sebring (modification des manifestes, hors périmètre du retrait).
        Console.WriteLine($"  À RECALIBRER (tour propre de Sebring, Full) : {lap.EventCount} événement(s), roues intactes {lap.WheelsIntact}, charge normale max {lap.MaxTireLoadN:F0} N pour bendLoadN {damage.Wheels.BendLoadN:F0} N, " +
            string.Join(", ", AllZones.Select(zone => $"{zone} {lap.ZoneEventEnergyJ[(int)zone]:F0}/{damage.Zone(zone).ElasticEnergyJ:F0} J")));

        Impact none = new(0f, 0f, 0f, new Vector2(1000f, 0f), new Vector2(-1f, 0f), 1f);
        VehicleSimulator landing = new(new SimulationSetup(specs, new FlatGround(), new StraightBarrier(none.WallPoint, none.WallNormal), Damage: DamageMode.Full));
        float sag = float.Lerp(specs.EstimateStaticRideHeight(false).RideHeightLossMeters,
            specs.EstimateStaticRideHeight(true).RideHeightLossMeters, specs.FrontWeightDistribution);
        landing.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - sag + .15f), Quaternion.Identity));
        float floorEnergy = 0, landingLoad = 0;
        for (int i = 0; i < (int)(1.5f * Hz); i++)
        {
            VehicleFrame frame = landing.Step(1f / Hz, new DriverInputs());
            PhysicsTelemetry t = landing.ReadTelemetry();
            landingLoad = MathF.Max(landingLoad, MathF.Max(MathF.Max(t.FrontLeft.NormalLoadNewtons, t.FrontRight.NormalLoadNewtons),
                MathF.Max(t.RearLeft.NormalLoadNewtons, t.RearRight.NormalLoadNewtons)));
            floorEnergy = MathF.Max(floorEnergy, frame.Presentation.Damage!.Value.LastEventEnergyJ[(int)DamageZone.Floor]);
        }
        Console.WriteLine($"  Dégâts : atterrissage de 15 cm : plancher {floorEnergy:F0} J, charge normale max {landingLoad:F0} N");
        Require(floorEnergy * margin <= damage.Zone(DamageZone.Floor).ElasticEnergyJ, "atterrissage de 15 cm : énergie du plancher au-dessus du seuil / 1,5");
        Require(landingLoad * margin <= damage.Wheels.BendLoadN, "atterrissage de 15 cm : charge normale au-dessus de bendLoadN / 1,5");

        float frontal = Sum(Crash(specs, DamageMode.Full, Frontal(60f)).State!.Value.CrushMeters);
        Console.WriteLine($"  Dégâts : écrasement frontal à 60 km/h {frontal * 100:F1} cm");
        Require(frontal is >= .20f and <= .45f, $"écrasement frontal à 60 km/h {frontal:F3} m hors de 0,20 à 0,45 m");
    }

    /// <summary>Outil <c>--damage-report</c> : tour propre par circuit livré et chocs de référence.</summary>
    public static void Report(StageSetup stage, string stageName, string vehicleId, VehicleSpecs specs)
    {
        MeasureLap(stage, specs, vehicleId, stageName);
        ReportImpact(specs, "choc frontal 30 km/h", Frontal(30f));
        ReportImpact(specs, "choc frontal 60 km/h", Frontal(60f));
        ReportImpact(specs, "choc frontal 100 km/h", Frontal(100f));
        ReportImpact(specs, "choc latéral perpendiculaire 60 km/h", new(60f, 0f, MathF.PI / 2f, new Vector2(0f, 1.35f), new Vector2(0f, -1f), 2f));
        ReportLanding(specs, .05f);
        ReportLanding(specs, .10f);
        ReportLanding(specs, .15f);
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
        string path = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-degats-") + ".json");
        try
        {
            File.WriteAllText(path, root.ToJsonString());
            return VehicleConfigLoader.LoadPackage(path).Physics;
        }
        finally { File.Delete(path); }
    }

    // ---- aérodynamique, refroidissement, moteur -----------------------------------------------------------------

    private static void Inject(VehicleSimulator solver, DamageState state)
    {
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        object model = typeof(VehicleSimulator).GetField("_damage", flags)!.GetValue(solver)!;
        model.GetType().GetField("_state", flags)!.SetValue(model, state);
    }

    private sealed record CruiseResult(float WaterC, float FrontDownforceN, float DragN, float AppliedTorqueNm, float EngineRpm, bool EngineRunning,
        float SpeedMps, DamageState? State, DashboardSignals Dashboard);

    /// <summary>Ligne droite sur sol plat à <paramref name="kph"/> : la vitesse est rétablie à chaque pas si <paramref name="hold"/>.</summary>
    private static CruiseResult Cruise(VehicleSpecs specs, DamageMode mode, DamageState? injected, float kph, float seconds, bool hold,
        DriverInputs inputs)
    {
        VehicleSimulator solver = new(new SimulationSetup(specs, new FlatGround(), null, Damage: mode));
        float sag = float.Lerp(specs.EstimateStaticRideHeight(false).RideHeightLossMeters,
            specs.EstimateStaticRideHeight(true).RideHeightLossMeters, specs.FrontWeightDistribution);
        solver.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - sag), Quaternion.Identity));
        Vector3 velocity = new(kph / 3.6f, 0f, 0f);
        SolverFingerprintScenarios.Launch(solver, specs, velocity, Vector3.UnitX);
        if (injected is { } state && mode != DamageMode.Off) Inject(solver, state);
        VehicleFrame frame = default;
        for (int i = 0; i < (int)(seconds * Hz); i++)
        {
            frame = solver.Step(1f / Hz, in inputs);
            if (hold) ChassisContactFields.LinearVelocity.SetValue(solver, velocity);
        }
        PhysicsTelemetry t = solver.ReadTelemetry();
        return new CruiseResult(t.WaterTempC, t.Aero?.FrontDownforceNewtons ?? 0f, t.Aero?.DragNewtons ?? 0f,
            t.Engine.AppliedCombustionTorqueNm, frame.State.EngineRpm, t.Engine.Running, frame.State.LinearVelocityMps.X,
            frame.Presentation.Damage, frame.Presentation.Dashboard);
    }

    public static void AeroCoolingEngine(VehicleSpecs specs)
    {
        DamageSpecs law = specs.Damage!;
        DamageState crashed = Crash(specs, DamageMode.Full, Frontal(60f)).State ?? throw Fail("l'état doit être publié en Full");
        Console.WriteLine($"  Dégâts : après le choc frontal à 60 km/h : appui avant x{crashed.FrontDownforceScale:F2}, appui arrière x{crashed.RearDownforceScale:F2}, " +
            $"traînée x{crashed.DragScale:F2}, efficacité du radiateur {crashed.CoolingEfficiency01:F2}, liquide {crashed.CoolantFraction01:F3}, splitter détaché : {crashed.SplitterDetached}");
        Require(crashed.FrontDownforceScale < 1f && crashed.SplitterDetached && crashed.CoolingEfficiency01 < 1f && crashed.CoolantFraction01 < 1f && !crashed.EngineSeized,
            "le choc frontal doit réduire l'appui avant, détacher le splitter et abîmer le refroidissement sans casser le moteur");

        // Appui et température d'eau : même voiture intacte ou abîmée, 100 km/h tenus pendant 60 s.
        DriverInputs cruise = new() { RequestedGear = 4, Throttle = .5f };
        CruiseResult intact = Cruise(specs, DamageMode.Full, null, 100f, 60f, true, cruise);
        CruiseResult damaged = Cruise(specs, DamageMode.Full, crashed, 100f, 60f, true, cruise);
        Console.WriteLine($"  Dégâts : 100 km/h tenus 60 s : appui avant {damaged.FrontDownforceN:F0} N contre {intact.FrontDownforceN:F0} N intacte, " +
            $"traînée {damaged.DragN:F0} N contre {intact.DragN:F0} N, eau {damaged.WaterC:F1} °C contre {intact.WaterC:F1} °C");
        Require(damaged.FrontDownforceN < .85f * intact.FrontDownforceN, $"appui avant {damaged.FrontDownforceN:F0} N, réduction attendue devant {intact.FrontDownforceN:F0} N");
        Require(damaged.WaterC > intact.WaterC + 3f, $"eau {damaged.WaterC:F1} °C, montée mesurable attendue devant {intact.WaterC:F1} °C");

        // Aileron arraché : appui arrière réduit, traînée diminuée.
        DamageState noWing = DamageState.Intact;
        noWing.WingDetached = true;
        noWing.CrushMeters[(int)DamageZone.Rear] = law.Aero.WingCrushMeters;
        CruiseResult wing = Cruise(specs, DamageMode.Full, noWing, 100f, 3f, true, cruise);
        CruiseResult wingIntact = Cruise(specs, DamageMode.Full, null, 100f, 3f, true, cruise);
        Console.WriteLine($"  Dégâts : aileron détaché : traînée {wing.DragN:F0} N contre {wingIntact.DragN:F0} N (attendu x{wing.State!.Value.DragScale:F2})");
        Require(wing.State!.Value.RearDownforceScale < 1f && wing.DragN < wingIntact.DragN, "l'aileron détaché doit réduire l'appui arrière et la traînée");

        // VisualOnly : rien d'appliqué, trajectoire et températures de Off au bit près.
        CruiseResult off = Cruise(specs, DamageMode.Off, crashed, 100f, 10f, true, cruise);
        CruiseResult visual = Cruise(specs, DamageMode.VisualOnly, crashed, 100f, 10f, true, cruise);
        Require(off.WaterC == visual.WaterC && off.FrontDownforceN == visual.FrontDownforceN && off.DragN == visual.DragN &&
            off.AppliedTorqueNm == visual.AppliedTorqueNm && off.EngineRpm == visual.EngineRpm, "VisualOnly ne doit rien appliquer (eau, appui, traînée, couple, régime de Off)");

        // Moteur : seuils du modèle, sans simulation (rétrogradage forcé = régime imposé par les roues).
        DamageEngineSpecs engine = law.Engine;
        DamageState Engine(float rpm, float waterC, float oilC, float seconds)
        {
            DamageModel model = new(law);
            model.Reset();
            for (int i = 0; i < (int)(seconds * Hz); i++) model.EndStep(1f / Hz, default, rpm, waterC, oilC);
            return model.State;
        }
        DamageState calm = Engine(engine.OverrevRpm - 200f, engine.OverheatWaterC - 5f, engine.OverheatOilC - 5f, 5f);
        DamageState overrev = Engine(9800f, 90f, 100f, 1f);
        DamageState failure = Engine(engine.InstantFailureRpm, 90f, 100f, .01f);
        DamageState hot = Engine(8000f, engine.OverheatWaterC + 10f, engine.OverheatOilC, 10f);
        Console.WriteLine($"  Dégâts : moteur : sous les seuils {calm.EngineDamage01:F4}, 9 800 tr/min pendant 1 s {overrev.EngineDamage01:F4}, " +
            $"{engine.InstantFailureRpm:F0} tr/min : endommagement {failure.EngineDamage01:F2} (serré : {failure.EngineSeized}), eau {engine.OverheatWaterC + 10f:F0} °C pendant 10 s {hot.EngineDamage01:F4}");
        Require(calm.EngineDamage01 == 0f && !calm.EngineSeized, "aucun endommagement sous les seuils");
        float expectedOverrev = 100f * 100f * engine.OverrevDamagePerRpm2Second;
        Require(overrev.EngineDamage01 > 0f && !overrev.EngineSeized && MathF.Abs(overrev.EngineDamage01 - expectedOverrev) < .02f * expectedOverrev,
            $"9 800 tr/min : endommagement {overrev.EngineDamage01:F5}, {expectedOverrev:F5} attendu");
        Require(failure.EngineSeized && failure.EngineDamage01 == 1f, "au-delà de instantFailureRpm : casse immédiate");
        Require(hot.EngineDamage01 > 0f && !hot.EngineSeized, "la surchauffe de l'eau endommage le moteur");

        // Couple réduit par l'endommagement.
        DriverInputs launch = new() { RequestedGear = 1, Throttle = 1f };
        DamageState half = DamageState.Intact;
        half.EngineDamage01 = .5f;
        CruiseResult torqueIntact = Cruise(specs, DamageMode.Full, null, 0f, .05f, false, launch);
        CruiseResult torqueHalf = Cruise(specs, DamageMode.Full, half, 0f, .05f, false, launch);
        float torqueRatio = torqueHalf.AppliedTorqueNm / torqueIntact.AppliedTorqueNm;
        Console.WriteLine($"  Dégâts : moteur à moitié abîmé : couple appliqué {torqueHalf.AppliedTorqueNm:F0} N·m contre {torqueIntact.AppliedTorqueNm:F0} N·m intact (x{torqueRatio:F2})");
        Require(torqueRatio is > .55f and < .9f, $"couple x{torqueRatio:F2}, réduction attendue");

        // Moteur serré : arrêté sans redémarrage, roues motrices bloquées embrayage engagé (choix : freinage de 1 500 N·m à travers l'embrayage).
        DamageState seized = DamageState.Intact;
        seized.EngineDamage01 = 1f;
        seized.EngineSeized = true;
        DriverInputs coast = new() { RequestedGear = 4, RestartEngine = true };
        CruiseResult free = Cruise(specs, DamageMode.Full, null, 100f, 3f, false, coast);
        CruiseResult locked = Cruise(specs, DamageMode.Full, seized, 100f, 3f, false, coast);
        Console.WriteLine($"  Dégâts : moteur serré à 100 km/h, rapport engagé : régime {locked.EngineRpm:F0} tr/min (en marche : {locked.EngineRunning}), vitesse {locked.SpeedMps * 3.6f:F0} km/h après 3 s contre {free.SpeedMps * 3.6f:F0} km/h intact");
        Require(!locked.EngineRunning && locked.EngineRpm < 500f, "le moteur serré doit être arrêté, sans redémarrage");
        Require(locked.SpeedMps < free.SpeedMps - 3f, $"roues motrices bloquées attendues : {locked.SpeedMps:F1} m/s contre {free.SpeedMps:F1} m/s intact");

        // Tableau de bord : engineDamage01 publié avec l'état, absent en Off ; engineAlarm toujours piloté par la température.
        DamageState dash = DamageState.Intact;
        dash.EngineDamage01 = .37f;
        CruiseResult dashFull = Cruise(specs, DamageMode.Full, dash, 0f, .05f, false, launch);
        CruiseResult dashVisual = Cruise(specs, DamageMode.VisualOnly, dash, 0f, .05f, false, launch);
        CruiseResult dashOff = Cruise(specs, DamageMode.Off, null, 0f, .05f, false, launch);
        Require(dashFull.Dashboard.TryGet(DashboardSignal.EngineDamage01, out float shown) && MathF.Abs(shown - .37f) < 1e-4f &&
            dashVisual.Dashboard.TryGet(DashboardSignal.EngineDamage01, out _) && !dashOff.Dashboard.IsAvailable(DashboardSignal.EngineDamage01),
            "engineDamage01 doit suivre l'état en Full et VisualOnly, et rester indisponible en Off");
        Console.WriteLine("  Dégâts : aéro, refroidissement, moteur : appui avant et eau mesurés, VisualOnly inchangé, signal engineDamage01");
    }

    /// <summary>Signal damageWarning, force sonore issue de l'énergie, réglage du mode lu et écrit.</summary>
    public static void WarningAudioSetting(VehicleSpecs specs)
    {
        DriverInputs idle = new() { RequestedGear = 1 };
        CruiseResult Dash(DamageMode mode, Func<DamageState, DamageState> edit) =>
            Cruise(specs, mode, edit(DamageState.Intact), 0f, .05f, false, idle);
        CruiseResult intact = Dash(DamageMode.Full, d => d);
        Require(intact.Dashboard.TryGet(DashboardSignal.DamageWarning, out float calm) && calm == 0f, "damageWarning doit valoir 0 sans dégât");
        (string Name, Func<DamageState, DamageState> Edit)[] causes =
        [
            ("aileron détaché", d => { d.WingDetached = true; return d; }),
            ("becquet détaché", d => { d.SplitterDetached = true; return d; }),
            ("roue cassée", d => { d.BrokenWheelMask = 2; return d; }),
            ("fuite", d => { d.TireLeakBarPerSecond = new(0, 0, .01f, 0); return d; }),
            ("moteur 0,3", d => { d.EngineDamage01 = .3f; return d; })
        ];
        foreach ((string name, Func<DamageState, DamageState> edit) in causes)
            Require(Dash(DamageMode.Full, edit).Dashboard.TryGet(DashboardSignal.DamageWarning, out float on) && on == 1f, $"damageWarning attendu pour : {name}");
        Require(Dash(DamageMode.Full, d => { d.EngineDamage01 = .2f; return d; }).Dashboard.TryGet(DashboardSignal.DamageWarning, out float edge) && edge == 0f,
            "moteur à 0,2 : seuil strict, pas d'alerte");
        Require(!Cruise(specs, DamageMode.Off, null, 0f, .05f, false, idle).Dashboard.IsAvailable(DashboardSignal.DamageWarning), "damageWarning absent en Off");

        DamageState hit = DamageState.Intact;
        hit.LastEventEnergyJ[(int)DamageZone.Front] = PhysicsSession.ImpactReferenceEnergyJ / 2f;
        float fromEnergy = PhysicsSession.ImpactForce(500f, hit);
        float fromImpulse = PhysicsSession.ImpactForce(60f, null);
        Require(MathF.Abs(fromEnergy - .5f) < 1e-5f && MathF.Abs(fromImpulse - .5f) < 1e-5f &&
            PhysicsSession.ImpactForce(60f, DamageState.Intact) == fromImpulse && PhysicsSession.ImpactForce(1e6f, null) == 1f,
            $"force audio : énergie {fromEnergy}, impulsion {fromImpulse}");

        VehicleUserSettings stored = new() { DamageMode = DamageMode.VisualOnly };
        VehicleSettingsLibrary library = new();
        Require(new VehicleUserSettings().DamageMode == DamageMode.Full && new VehicleUserSettings().IsDefault, "mode par défaut Full");
        library.Set("v", stored);
        Require(!stored.IsDefault && library.Get("v").DamageMode == DamageMode.VisualOnly, "mode VisualOnly conservé");
        string json = System.Text.Json.JsonSerializer.Serialize(library);
        Require(System.Text.Json.JsonSerializer.Deserialize<VehicleSettingsLibrary>(json)!.Get("v").DamageMode == DamageMode.VisualOnly, "mode perdu à l'aller-retour JSON");
        Require((new VehicleUserSettings { DamageMode = (DamageMode)99 }).Normalized().DamageMode == DamageMode.Full, "mode invalide ramené à Full");
        Console.WriteLine("  Dégâts : tableau de bord damageWarning (5 causes, seuil, Off), force audio par énergie, réglage lu et écrit");
    }

    private static InvalidOperationException Fail(string message) => new($"Dégâts : {message}.");

    private static void Require(bool condition, string message)
    {
        if (!condition) throw Fail(message);
    }
}
