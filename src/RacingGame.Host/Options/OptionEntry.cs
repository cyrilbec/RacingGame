namespace RacingGame.Host;

/// <summary>Ligne de la table du catalogue : descripteur et délégués de lecture, d'écriture, de visibilité et de choix.</summary>
internal sealed class OptionEntry(OptionDescriptor descriptor, Func<OptionValue> read, Func<OptionValue, bool> write)
{
    public OptionDescriptor Descriptor { get; set; } = descriptor;
    public Func<OptionValue> Read { get; } = read;
    /// <summary>Écrit la valeur déjà validée ; faux si le magasin n'a pas pu l'enregistrer.</summary>
    public Func<OptionValue, bool> Write { get; } = write;
    public Func<bool>? Visible { get; init; }
    public Func<bool>? Enabled { get; init; }
    public Func<IReadOnlyList<OptionChoice>>? Choices { get; init; }
    /// <summary>Texte d'unité calculé à la lecture (remplace l'unité figée du descripteur).</summary>
    public Func<string>? UnitText { get; init; }
    /// <summary>Option de la requête de session : un <c>Set</c> accepté la marque modifiée.</summary>
    public bool InRequest { get; init; }
}
