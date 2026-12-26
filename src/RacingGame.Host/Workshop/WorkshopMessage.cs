using System.Text.Json;
using System.Text.Json.Serialization;

namespace RacingGame.Host.Workshop;

public enum WorkshopVerb
{
    /// <summary>Jeu → atelier : partie prête (<c>Vehicle</c>, <c>Manifest</c> = chemin du fichier, <c>Stage</c>, <c>Rate</c>, <c>Weight</c> du joueur s'il en a un).</summary>
    Hello,
    /// <summary>Atelier → jeu : voiture d'un réglage (<c>Slot</c>, <c>Manifest</c> = texte de <c>vehicle.json</c>, <c>Mix</c>). Réponse : même verbe, <c>Text</c> = erreur ou vide.</summary>
    Car,
    /// <summary>Rouler avec le réglage <c>Slot</c> ; <c>Text</c> : avis à montrer dans le jeu. Le jeu répond par le réglage réellement actif.</summary>
    Use,
    /// <summary>Retenir ici le point de retour.</summary>
    Mark,
    /// <summary>Revenir au point retenu.</summary>
    Return,
    /// <summary>Revenir <c>Seconds</c> secondes en arrière.</summary>
    Rewind,
    /// <summary>Atelier → jeu : avis à montrer dans le jeu. Jeu → atelier : résultat d'une demande.</summary>
    Notice,
    /// <summary>Jeu → atelier : relevés (<see cref="WorkshopPoint"/> bout à bout).</summary>
    Points,
    /// <summary>Jeu → atelier : bouton ou touche enfoncé pendant la conduite (<c>Text</c> = nom stable).</summary>
    Press,
}

/// <summary>Réglages du joueur imposés par un essai ; les champs nuls gardent ceux du profil.</summary>
public sealed record WorkshopMix(float? Lateral = null, float? Vertical = null, float? Longitudinal = null, float? Detail = null, float? DetailCutoffHertz = null,
    float? SteeringSystem = null, float? FilterHertz = null);

/// <summary>Message de l'atelier voiture : une ligne JSON sur le tube <see cref="PipeName"/>, ouvert par l'atelier.</summary>
public sealed record WorkshopMessage(WorkshopVerb Verb)
{
    public const string PipeName = "RacingGame.Workshop";

    public int Slot { get; init; }
    public string? Text { get; init; }
    public string? Manifest { get; init; }
    public string? Vehicle { get; init; }
    public string? Stage { get; init; }
    public int Rate { get; init; }
    public float? Weight { get; init; }
    public float Seconds { get; init; }
    public WorkshopMix? Mix { get; init; }
    public byte[]? Points { get; init; }

    public string ToLine() => JsonSerializer.Serialize(this, WorkshopJsonContext.Default.WorkshopMessage);

    /// <summary>Message d'une ligne ; nul si elle est illisible.</summary>
    public static WorkshopMessage? Parse(string line)
    {
        try { return JsonSerializer.Deserialize(line, WorkshopJsonContext.Default.WorkshopMessage); }
        catch (JsonException) { return null; }
    }
}

[JsonSourceGenerationOptions(DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault, UseStringEnumConverter = true)]
[JsonSerializable(typeof(WorkshopMessage))]
internal sealed partial class WorkshopJsonContext : JsonSerializerContext;
