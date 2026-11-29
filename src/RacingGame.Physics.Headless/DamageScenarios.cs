using System.Numerics;
using System.Text.Json.Nodes;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using RacingGame.Session.Replay;

namespace RacingGame.Physics.Headless;

/// <summary>Plan 14, prompt 01 : chaîne de configuration des dégâts (manifeste, zones, mode, rejeu), sans effet sur la conduite.</summary>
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
