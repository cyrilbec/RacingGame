namespace RacingGame.Session;

public sealed partial class PhysicsSession
{
    /// <summary>Prélèvement des voitures pour les oiseaux ; null tant que <see cref="ConfigureWildlifeTraffic"/> n'est pas appelé.</summary>
    public WildlifeTrafficQueue? WildlifeTraffic { get; private set; }

    /// <summary>Alloue la file (plan 64) ; sans cet appel, aucune mémoire n'est prise.</summary>
    public void ConfigureWildlifeTraffic() => WildlifeTraffic ??= new();
}
