using System.Text.Json;
using System.Text.Json.Serialization;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Configuration;

public sealed partial class VehiclePackageDefinition
{
    /// <summary>
    /// Optional <c>physicsModel</c> block (plan 108): the new physics mode of this car, kept as raw JSON and parsed by
    /// <see cref="PhysicsModelParser"/> (messages naming the JSON path). Obligatoire : un manifeste sans bloc est refusé. Internal: the reflection fingerprint of
    /// the manifests (JsonContextScenarios) lists public members only and must not move.
    /// </summary>
    [JsonInclude] internal JsonElement? PhysicsModel { get; init; }

    /// <summary>
    /// Reads the <c>physicsModel</c> block into <see cref="VehicleConfiguration.PhysicsModel"/>. An absent or null block is a load error. Any block is parsed, and an unknown, incomplete or invalid one is a load error,
    /// never a silent fallback.
    /// </summary>
    internal VehiclePackageDefinition WithPhysicsModel()
    {
        if (PhysicsModel is not { ValueKind: not JsonValueKind.Null } block)
            throw new InvalidDataException("physicsModel : bloc obligatoire");
        Physics.PhysicsModel = PhysicsModelParser.Parse(block, Physics);
        return this;
    }
}

public sealed partial class VehicleConfiguration
{
    /// <summary>New physics mode read from the package's <c>physicsModel</c> block by <see cref="VehicleConfigLoader.LoadPackage(Stream)"/>; null = historical. Internal (not part of the manifest fingerprint).</summary>
    internal PhysicsModelSpecs? PhysicsModel { get; set; }
}

/// <summary>Identity of the physics mode of a loaded vehicle, for the replay signature and the caches.</summary>
public static class PhysicsModelConfiguration
{
    /// <summary>Revision of the car's <c>physicsModel</c> block, <see cref="PhysicsModelRevision.Historical"/> (0) without a block.</summary>
    public static int RevisionOf(VehicleConfiguration physics)
    {
        ArgumentNullException.ThrowIfNull(physics);
        return physics.PhysicsModel?.Revision ?? PhysicsModelRevision.Historical;
    }
}
