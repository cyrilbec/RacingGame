namespace RacingGame.Host;

/// <summary>
/// Export de l'API C (<c>EntryPoint</c> de <c>RacingGame.Host.Native</c>) par lequel un client natif obtient ce que ce membre rend ou fait.
/// Garde-fou G3 (RG1003) : tout membre d'une interface publique du contrat le porte, sauf dette listée.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Property | AttributeTargets.Event, Inherited = false)]
public sealed class NativeExportAttribute(string entryPoint) : Attribute
{
    public string EntryPoint { get; } = entryPoint;
}
