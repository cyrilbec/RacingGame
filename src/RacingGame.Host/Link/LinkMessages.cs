using System.Text.Json;
using System.Text.Json.Serialization;

namespace RacingGame.Host;

// Messages du lien jeu <-> launcher (contrat-lien.md, tableau « Tube »). Une ligne JSON par message, champ <c>type</c> en tête (polymorphisme source-generated, sans réflexion).

/// <summary>Un message du tube ; <see cref="LinkProtocol"/> le (dé)sérialise.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(HelloMessage), "hello")]
[JsonDerivedType(typeof(WelcomeMessage), "welcome")]
[JsonDerivedType(typeof(StateMessage), "state")]
[JsonDerivedType(typeof(SetMessage), "set")]
[JsonDerivedType(typeof(SetResultMessage), "setResult")]
[JsonDerivedType(typeof(PausedMessage), "paused")]
[JsonDerivedType(typeof(ResumedMessage), "resumed")]
[JsonDerivedType(typeof(EndedMessage), "ended")]
[JsonDerivedType(typeof(ResumeMessage), "resume")]
[JsonDerivedType(typeof(RestartMessage), "restart")]
[JsonDerivedType(typeof(QuitMessage), "quit")]
internal interface ILinkMessage;

/// <summary>Option dans un <c>state</c> : valeur numérique, choix, visible, actif, choix d'un <see cref="OptionKind.Choice"/>.</summary>
internal sealed record WireOption(string Id, double N, string? C, bool V, bool E, IReadOnlyList<OptionChoice>? Choices);

internal sealed record HelloMessage(int Version, string Engine, int Pid, long Window) : ILinkMessage;
internal sealed record WelcomeMessage(int Version, int Pid, long Window) : ILinkMessage;
/// <param name="Descriptors">Descripteurs du jeu (bornes dépendantes du véhicule comprises), remplacés en bloc avec les états ; omis si null.</param>
internal sealed record StateMessage(long Revision, IReadOnlyList<WireOption> Options, IReadOnlyList<OptionDescriptor>? Descriptors = null) : ILinkMessage;
internal sealed record SetMessage(int Seq, string Id, double N, string? C) : ILinkMessage;
internal sealed record SetResultMessage(int Seq, OptionSetStatus Status) : ILinkMessage;
internal sealed record PausedMessage(string Page) : ILinkMessage;
internal sealed record ResumedMessage : ILinkMessage;
internal sealed record EndedMessage(string Reason) : ILinkMessage;
internal sealed record ResumeMessage : ILinkMessage;
internal sealed record RestartMessage : ILinkMessage;
internal sealed record QuitMessage : ILinkMessage;

internal static class LinkProtocol
{
    public const int Version = 1;

    /// <summary>Une ligne JSON (sans le saut de ligne), champ <c>type</c> en tête.</summary>
    public static string Serialize(ILinkMessage message) => JsonSerializer.Serialize(message, LinkJsonContext.Default.ILinkMessage);

    /// <summary>Message d'une ligne ; null si le type est inconnu (ligne ignorée) ou la ligne illisible.</summary>
    public static ILinkMessage? Parse(string line)
    {
        try { return JsonSerializer.Deserialize(line, LinkJsonContext.Default.ILinkMessage); }
        catch (Exception e) when (e is JsonException or NotSupportedException or ArgumentException) { return null; }
    }
}

/// <summary>Métadonnées JSON générées (sans réflexion, NativeAOT) du lien : compact, noms en camelCase, énumérations en texte.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, UseStringEnumConverter = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(ILinkMessage))]
[JsonSerializable(typeof(HelloMessage))]
[JsonSerializable(typeof(WelcomeMessage))]
[JsonSerializable(typeof(StateMessage))]
[JsonSerializable(typeof(SetMessage))]
[JsonSerializable(typeof(SetResultMessage))]
[JsonSerializable(typeof(PausedMessage))]
[JsonSerializable(typeof(ResumedMessage))]
[JsonSerializable(typeof(EndedMessage))]
[JsonSerializable(typeof(ResumeMessage))]
[JsonSerializable(typeof(RestartMessage))]
[JsonSerializable(typeof(QuitMessage))]
internal sealed partial class LinkJsonContext : JsonSerializerContext
{
}
