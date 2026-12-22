using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Dashboard;
using RacingGame.Physics.Setup;
using RacingGame.Physics.Suspension;

namespace RacingGame.Physics.Configuration;

/// <summary>Loads the supplied vehicle data and maps the fields supported by this physics contract.</summary>
public static class VehicleConfigLoader
{
    public static VehicleConfiguration Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        using FileStream stream = File.OpenRead(path);
        VehicleConfiguration config = Deserialize(stream, PhysicsJsonContext.Vehicle.VehicleConfiguration)
            ?? throw new InvalidDataException("Vehicle configuration is empty.");
        config.Validate();
        return config;
    }

    /// <summary>Parses and validates a standalone <c>dashboardLights</c> object, as found in vehicle.json.</summary>
    public static DashboardLightsConfiguration ParseDashboardLights(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        DashboardLightsConfiguration configuration = JsonSerializer.Deserialize(json, PhysicsJsonContext.Vehicle.DashboardLightsConfiguration)
            ?? throw new InvalidDataException("dashboardLights is empty.");
        configuration.Validate();
        return configuration;
    }

    public static VehiclePackageDefinition LoadPackage(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        using FileStream stream = File.OpenRead(path);
        return LoadPackage(stream);
    }

    public static VehiclePackageDefinition LoadPackage(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        VehiclePackageDefinition package = Deserialize(stream, PhysicsJsonContext.Vehicle.VehiclePackageDefinition)
            ?? throw new InvalidDataException("Vehicle package is empty.");
        if (package.SchemaVersion != 1)
            throw new InvalidDataException($"Unsupported vehicle schema version {package.SchemaVersion}. Expected 1.");
        if (string.IsNullOrWhiteSpace(package.Id) || string.IsNullOrWhiteSpace(package.DisplayName) ||
            package.Physics is null || package.Visual is null)
            throw new InvalidDataException("Vehicle package requires an id, display name, physics and visual settings.");

        package.Physics.Validate();
        package.Visual.Validate();
        package.Audio?.Validate();
        package.DashboardLights?.Validate();
        package.DashboardDisplay?.Validate();
        package.LapTimerDisplay?.Validate();
        package.ValidateSetup();
        return package.WithPhysicsModel();
    }

    /// <summary>
    /// Charge le manifeste avec le réglage du garage appliqué à sa physique, avant le calcul des <c>VehicleSpecs</c>. Réglage nul ou
    /// d'origine : exactement <see cref="LoadPackage(Stream)"/>. Les valeurs ramenées aux bornes et les réglages ignorés sont rapportés à <paramref name="diagnostics"/>.
    /// </summary>
    public static VehiclePackageDefinition LoadPackage(Stream stream, VehicleSetup? setup, ICollection<string>? diagnostics = null)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (setup is null || setup.IsOrigin) return LoadPackage(stream);
        JsonObject root = JsonNode.Parse(stream) as JsonObject ?? throw new InvalidDataException("Vehicle package is empty.");
        JsonObject applied = VehicleSetupApplier.Apply(root, setup, diagnostics);
        using MemoryStream patched = new();
        using (Utf8JsonWriter writer = new(patched)) applied.WriteTo(writer);
        patched.Position = 0;
        return LoadPackage(patched);
    }

    private static readonly string[] MovedCamberKeys = ["camberThrustPerRad", "camberGripOptimumRadians", "camberGripLossPerRad2"];

    /// <summary>Clé de carrossage encore saisie dans <c>tires.frontModel</c> / <c>rearModel</c> (plan 120, prompt 08) : son chemin et l'essieu du bloc physicsModel qui la porte désormais.</summary>
    private static (string Path, string Axle)? MovedCamberKey(JsonException error)
    {
        string path = error.Path ?? string.Empty;
        string? key = MovedCamberKeys.FirstOrDefault(candidate => path.EndsWith("." + candidate, StringComparison.Ordinal) ||
            error.Message.Contains($"'{candidate}'", StringComparison.Ordinal));
        if (key is null) return null;
        if (path.Contains("frontModel", StringComparison.Ordinal)) return (path, "front");
        if (path.Contains("rearModel", StringComparison.Ordinal)) return (path, "rear");
        return null;
    }

    private static T? Deserialize<T>(Stream stream, JsonTypeInfo<T> typeInfo)
    {
        try { return JsonSerializer.Deserialize(stream, typeInfo); }
        catch (JsonException ex) when (MovedCamberKey(ex) is { } moved)
        {
            throw new InvalidDataException($"{moved.Path} : déplacée dans physicsModel.{moved.Axle}", ex);
        }
        catch (JsonException ex) when (ex.Path is { } path &&
            (path.Contains(".surfaces.", StringComparison.OrdinalIgnoreCase)) &&
            (path.EndsWith(".gravel", StringComparison.OrdinalIgnoreCase) ||
             path.EndsWith(".dirt", StringComparison.OrdinalIgnoreCase) ||
             path.EndsWith(".mud", StringComparison.OrdinalIgnoreCase) ||
             path.EndsWith(".snow", StringComparison.OrdinalIgnoreCase) ||
             path.EndsWith(".ice", StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidDataException("Les profils hors piste du véhicule ont été supprimés : utiliser surfaces.json.", ex);
        }
    }
}

public sealed partial class VehicleConfiguration
{
    // Retain model-specific tuning blocks until the corresponding solver stages consume them.
    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalSpecs { get; set; }
    public float WheelbaseMeters { get; init; }
    public float FrontTrackMeters { get; init; }
    public float RearTrackMeters { get; init; }
    /// <summary>Required mass breakdown (X forward from the axle midpoint, Y left, Z height above the ground).</summary>
    public List<MassComponentConfiguration>? MassComponents { get; init; }
    public List<ChassisCollisionSphereConfiguration>? ChassisCollisionSpheres { get; init; }
    public ChassisGroundProbesConfiguration? ChassisGroundProbes { get; init; }
    public float WheelRadiusMeters { get; init; }
    /// <summary>Front wheel radius (m, 0.1 to 1.5) when it differs from <see cref="WheelRadiusMeters"/>, the rear radius; null = same radius on both axles. Internal: the reflection fingerprint of the manifests (JsonContextScenarios) lists public members only and must not move.</summary>
    [JsonInclude] internal float? FrontWheelRadiusMeters { get; init; }
    public float SteeringRatio { get; init; }
    public float MaximumRoadWheelAngleRadians { get; set; } = 0.52f;
    public SteeringSpecs? Steering { get; init; }
    public float SteeringRateRadPerSecond { get; set; } = 2.5f;
    /// <summary>Lateral acceleration assumed by the digital-steering tarmac assist when limiting the road-wheel angle.</summary>
    public float AssistLateralAccelerationMps2 { get; set; } = 8f;
    public float? AerodynamicDragKgPerMeter { get; init; }
    public AerodynamicsSpec? Aerodynamics { get; init; }
    public float? FrontBrakeTorqueNm { get; init; }
    public float? RearBrakeTorqueNm { get; init; }
    /// <summary>Plan 112 <c>physics.brakes</c> block (thermal model of the discs); internal, outside the public fingerprint.</summary>
    [JsonInclude] internal BrakesConfiguration? Brakes { get; init; }
    /// <summary><c>physics.chassis</c> block (torsion of the body); internal, outside the public fingerprint.</summary>
    [JsonInclude] internal ChassisConfiguration? Chassis { get; init; }
    /// <summary>Tank capacity from <c>physics.fuel.capacityKg</c>; 0 without a fuel block.</summary>
    public float FuelCapacityKg => Fuel?.CapacityKg ?? 0f;
    public PitLimiterSpecs? PitLimiter { get; init; }
    public DamageSpecs? Damage { get; init; }
    public FuelSpecs? Fuel { get; init; }
    public EngineThermalSpecs? EngineThermal { get; init; }
    public UpshiftSpecs? Upshift { get; init; }
    /// <summary>Optional electronic aids fitted to the car.</summary>
    public DriverAidsConfiguration? DriverAids { get; init; }
    /// <summary>Settings adjustable from the cockpit; absent means the aids and maps are fixed.</summary>
    public CockpitSpecs? Cockpit { get; init; }
    public Drivetrain Drivetrain { get; init; }

    public EngineConfiguration Engine { get; set; } = new();
    public GearboxConfiguration Gearbox { get; set; } = new();
    public SuspensionConfiguration Suspension { get; set; } = new();
    public TireConfiguration Tires { get; set; } = new();
    public DifferentialSetConfiguration Differentials { get; set; } = new();
    private SurfaceSetConfiguration? _surfaces;
    private static readonly SurfaceSetConfiguration NoSurfaces = new();
    /// <summary>Asphalt multipliers of the single-compound layout; replaced by <c>tires.compounds[].surfaces</c> with a <c>compounds</c> block.</summary>
    public SurfaceSetConfiguration Surfaces { get => _surfaces ?? NoSurfaces; set => _surfaces = value; }
    internal bool HasSurfaces => _surfaces is not null;

    /// <summary>Reserved mass component name of the driver (exactly one).</summary>
    public const string DriverComponentName = "driver";
    /// <summary>Reserved mass component name of the fuel load (at most one).</summary>
    public const string FuelComponentName = "fuel";
    public const float MinimumDriverMassKg = 40f;
    public const float MaximumDriverMassKg = 150f;

    /// <summary>Driver mass of the manifest's <c>driver</c> component, in kilograms.</summary>
    [JsonIgnore]
    public float DefaultDriverMassKg => MassComponents?.FirstOrDefault(IsDriver)?.MassKg ?? 0f;

    /// <summary>Compounds the car can be fitted with (a single <c>slick</c> without a <c>compounds</c> block).</summary>
    [JsonIgnore]
    public IReadOnlyList<TireCompoundOption> TireCompoundOptions => Tires.Compounds?.List is { Count: > 0 } list
        ? [.. list.Select(variant => new TireCompoundOption(variant.Name ?? "", variant.Label ?? variant.Name ?? ""))]
        : [new TireCompoundOption(LegacyCompoundName, "Slicks")];

    /// <summary>Name of the compound used when none is requested.</summary>
    [JsonIgnore]
    public string DefaultTireCompound => Tires.Compounds?.List is { Count: > 0 } list ? Tires.Compounds.Default ?? list[0].Name ?? "" : LegacyCompoundName;

    /// <summary>Squeal character of a compound (null = the default one); the defaults when the compound declares none. An unknown name throws.</summary>
    public TireSquealSpecs TireSqueal(string? tireCompound = null) => Tires.Compounds?.Squeal(ResolveCompound(tireCompound).Name) ?? TireSquealSpecs.Default;

    internal const string LegacyCompoundName = "slick";

    /// <summary>Mass of the <c>fuel</c> component (the default load), or 0 without a <c>fuel</c> section.</summary>
    [JsonIgnore]
    public float DefaultFuelLoadKg => Fuel is null ? 0f : MassComponents?.FirstOrDefault(IsFuel)?.MassKg ?? 0f;

    private static bool IsDriver(MassComponentConfiguration? component) =>
        string.Equals(component?.Name, DriverComponentName, StringComparison.OrdinalIgnoreCase);

    private static bool IsFuel(MassComponentConfiguration? component) =>
        string.Equals(component?.Name, FuelComponentName, StringComparison.OrdinalIgnoreCase);
}

/// <summary>A compound a car can be fitted with: its name (stored in the replay) and the label shown in the menu.</summary>
public readonly record struct TireCompoundOption(string Name, string Label);
