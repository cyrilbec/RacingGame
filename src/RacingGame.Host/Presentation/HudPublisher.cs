namespace RacingGame.Host;

/// <summary>Plan 68 : publieur vide, rempli par un prompt suivant.</summary>
internal sealed class HudPublisher : IFramePublisher
{
    /// <summary>Densité du carburant (kg/L) de la ligne d'essence ; défaut de l'hôte.</summary>
    internal float FuelDensityKgPerLiter { get; set; } = 0.745f;
    /// <summary>Durée du rejeu (s) et message du verdict de lecture, affichés par le bandeau de rejeu.</summary>
    internal double ReplayDurationSeconds { get; set; }
    internal string ReplayVerdictMessage { get; set; } = "";

    public void Reset() { }

    public void Publish(in FrameContext context, ref FrameView view) { }
}
