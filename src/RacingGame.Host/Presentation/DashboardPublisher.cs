namespace RacingGame.Host;

/// <summary>Plan 68 : publieur vide, rempli par un prompt suivant.</summary>
internal sealed class DashboardPublisher : IFramePublisher
{
    /// <summary>Densité du carburant (kg/L) des écrans ; défaut de l'hôte.</summary>
    internal float FuelDensityKgPerLiter { get; set; } = 0.745f;

    public void Reset() { }

    public void Publish(in FrameContext context, ref FrameView view) { }
}
