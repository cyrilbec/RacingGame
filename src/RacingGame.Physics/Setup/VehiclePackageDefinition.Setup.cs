using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using RacingGame.Physics.Setup;

namespace RacingGame.Physics.Configuration;

public sealed partial class VehiclePackageDefinition
{
    /// <summary>
    /// Bloc facultatif <c>setup</c> à la racine du manifeste : bornes et pas des réglages du garage (<see cref="SetupCatalog"/>), une
    /// clé par réglage. Gardé en JSON brut : <see cref="VehicleSetupOffers"/> le croise avec la physique du manifeste. Interne : l'empreinte
    /// par réflexion des manifestes (JsonContextScenarios) ne liste que les membres publics et ne doit pas bouger. Absent : aucun réglage proposé.
    /// </summary>
    [JsonInclude] internal JsonElement? Setup { get; init; }

    /// <exception cref="InvalidDataException">Bloc <c>setup</c> invalide.</exception>
    internal void ValidateSetup()
    {
        if (Setup is not { ValueKind: not JsonValueKind.Null } block) return;
        VehicleSetupOffers.ParseBlock(JsonNode.Parse(block.GetRawText())!);
    }
}
