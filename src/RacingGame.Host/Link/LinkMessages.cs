namespace RacingGame.Host;

// Messages du lien jeu <-> launcher (contrat-lien.md, tableau « Tube »). Sérialisation au prompt 03.

/// <summary>Un message du tube ; <see cref="LinkProtocol"/> le (dé)sérialise.</summary>
internal interface ILinkMessage;

/// <summary>Option dans un <c>state</c> : valeur numérique, choix, visible, actif, choix d'un <see cref="OptionKind.Choice"/>.</summary>
internal sealed record WireOption(string Id, double N, string? C, bool V, bool E, IReadOnlyList<OptionChoice>? Choices);

internal sealed record HelloMessage(int Version, string Engine, int Pid, long Window) : ILinkMessage;
internal sealed record WelcomeMessage(int Version, int Pid, long Window) : ILinkMessage;
internal sealed record StateMessage(long Revision, IReadOnlyList<WireOption> Options) : ILinkMessage;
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
    public static string Serialize(ILinkMessage message) => throw new NotImplementedException();

    /// <summary>Message d'une ligne ; null si le type est inconnu (ligne ignorée) ou la ligne illisible.</summary>
    public static ILinkMessage? Parse(string line) => throw new NotImplementedException();
}