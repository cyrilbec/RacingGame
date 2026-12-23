using System.Text.Json;
using System.Text.Json.Serialization;
using RacingGame.AI.Limit;

namespace RacingGame.Harness;

/// <summary>
/// État d'un couple en cours de génération (<c>contrat-generation.md</c>, § 2) : révisions et empreintes qui disent s'il reste valable, dernière étape finie,
/// réglage courant, état de l'affinage en cours et journal. Flottants en aller-retour exact : une reprise rend le même fichier qu'une traite.
/// </summary>
public sealed record AiLimitState
{
    public const int CurrentSchemaVersion = 1;
    public int SchemaVersion { get; init; } = CurrentSchemaVersion;
    public required LimitRevisions Revisions { get; init; }
    public required string PhysicsHash { get; init; }
    public required string ModelSignature { get; init; }
    public required string EnvelopeHash { get; init; }
    /// <summary>Empreinte du couloir libre du circuit (<see cref="LimitFingerprint.Course"/>) : le circuit a-t-il changé.</summary>
    public required string CourseHash { get; init; }
    /// <summary>Réglages de la génération (nombres de générations, graine) : un autre jeu de réglages ne reprend pas l'état.</summary>
    public required string OptionsKey { get; init; }
    /// <summary>Dernière étape finie : 0 rien, 1 couloir ou import, 2 affinage large, 3 parts, 4 affinage fin.</summary>
    public int Step { get; init; }
    /// <summary>Numéro de la graine de l'affinage fin (0, puis 1 après un échec de validation).</summary>
    public int Attempt { get; init; }
    /// <summary>Le couple est parti du bloc affiné déjà livré (départ à chaud) : l'affinage large est sauté, à la reprise comme au premier passage.</summary>
    public bool WarmStart { get; init; }
    public LimitCorridor? SearchCorridor { get; init; }
    public LimitCorridor? DriveCorridor { get; init; }
    public LimitUse Use { get; init; }
    public float SlipTarget { get; init; } = .08f;
    public float HybridKilojoules { get; init; }
    /// <summary>Réglage courant ; nul quand l'étape 1 n'a trouvé aucun relais valide.</summary>
    public LimitTuning? Tuning { get; init; }
    /// <summary>Réglage à la fin de l'étape 3, repli d'une validation en échec.</summary>
    public LimitTuning? PreFine { get; init; }
    public LimitUse PreFineUse { get; init; }
    /// <summary>Affinage en cours, repris à sa dernière génération.</summary>
    public LimitRefineState? Refine { get; init; }
    public string[] Journal { get; init; } = [];
}

/// <summary>Lecture et écriture d'un état (JSON indenté, camelCase, source générée).</summary>
public static class AiLimitStateFile
{
    public static AiLimitState Load(string path)
    {
        using FileStream stream = File.OpenRead(path);
        return JsonSerializer.Deserialize(stream, AiLimitStateJsonContext.Default.AiLimitState) ?? throw new InvalidDataException($"Empty state file: {path}");
    }

    /// <summary>Écrit dans un fichier temporaire puis le renomme.</summary>
    public static void Save(string path, AiLimitState state)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temporary = path + "." + Environment.ProcessId + ".tmp";
        File.WriteAllText(temporary, Serialize(state));
        File.Move(temporary, path, overwrite: true);
    }

    public static string Serialize(AiLimitState state) => JsonSerializer.Serialize(state, AiLimitStateJsonContext.Default.AiLimitState);

    public static AiLimitState Parse(string json) =>
        JsonSerializer.Deserialize(json, AiLimitStateJsonContext.Default.AiLimitState) ?? throw new InvalidDataException("Empty state.");
}

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals)]
[JsonSerializable(typeof(AiLimitState))]
internal sealed partial class AiLimitStateJsonContext : JsonSerializerContext;
