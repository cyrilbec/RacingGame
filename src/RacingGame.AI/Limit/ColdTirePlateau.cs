namespace RacingGame.AI.Limit;

/// <summary>
/// Adhérence vers laquelle tendent des pneus partis à froid (<c>contrat-parts.md</c>, § 6) : <c>μ_f</c> monte de <c>c</c> à ce palier sur <see cref="LimitControl.ColdTireMeters"/>, et non à un.
/// Une voiture dont les pneus se stabilisent sous leur fenêtre (l'IndyCar chauffe ses avants lentement : 13 tours à Long Beach) ne retrouve jamais l'adhérence entière ; le palier est ce que
/// la température stabilisée (moins de 1 °C par tour) laisse, au rythme du niveau 100, du côté froid seulement (la perte à chaud est déjà dans les temps mesurés de la ligne).
/// Relevé par <c>IaLimiteScenarios.TireSettle</c> et contrôlé par le test <c>PneusFroids</c> : <c>μ_f</c> ne dépasse pas l'adhérence mesurée de plus de 0,01. Une voiture inconnue : un.
/// </summary>
public static class ColdTirePlateau
{
    private static readonly Dictionary<string, float> Measured = new(StringComparer.Ordinal)
    {
        ["porsche_992_gt3_cup"] = 1f,
        ["indycar_2026_road"] = .99f,
        ["2024_porsche_992_gt3_r"] = 1f,
        ["mercedes_amg_gt3"] = 1f,
    };

    /// <summary>Palier du véhicule <paramref name="vehicleId"/>, de .9 à 1.</summary>
    public static float Of(string vehicleId) => Measured.TryGetValue(vehicleId, out float plateau) ? plateau : 1f;
}
