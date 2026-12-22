namespace RacingGame.AI.Limit;

/// <summary>Capacité d'un pilote historique lue dans l'enveloppe mesurée (<c>contrat-parts.md</c>, § 8) : ce que le pilote à la limite donne à <see cref="AiDriver"/>
/// pour ses distances et ses plafonds, à la place d'une capacité factice.</summary>
public static class LimitCapability
{
    /// <summary>Vitesses de la mesure de l'adhérence latérale, en m/s : la plus basse et la plus haute lues sur l'enveloppe.</summary>
    private const float LowSpeedMps = 12f;
    private const float MinimumMps2 = .05f;

    /// <summary>
    /// Accélération et freinage lus par tranches de <see cref="DriverCapability.BinMps"/> (0,05 m/s² au moins), adhérence latérale <c>a + b·v²</c> ajustée sur les deux vitesses
    /// extrêmes (la plus basse lue et la vitesse maximale), vitesse maximale de l'enveloppe.
    /// </summary>
    public static DriverCapability From(LimitEnvelope envelope)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        float top = MathF.Max(envelope.MaxSpeedMps, 2f * DriverCapability.BinMps);
        int bins = (int)MathF.Ceiling(top / DriverCapability.BinMps) + 1;
        float[] acceleration = new float[bins], deceleration = new float[bins];
        for (int i = 0; i < bins; i++)
        {
            float speed = i * DriverCapability.BinMps;
            acceleration[i] = MathF.Max(envelope.DriveLimit(speed), MinimumMps2);
            deceleration[i] = MathF.Max(envelope.BrakeLimit(speed), MinimumMps2);
        }
        float low = MathF.Min(LowSpeedMps, top / 2f);
        float lowG = envelope.LateralLimit(low, 0f) / DriverCapability.Gravity, topG = envelope.LateralLimit(top, 0f) / DriverCapability.Gravity;
        float growth = (topG - lowG) / (top * top - low * low), baseG = lowG - growth * low * low;
        // The base grip must stay positive, as the capability requires: an envelope that loses grip with the speed is flattened at its lowest.
        if (!(baseG > .1f)) (baseG, growth) = (MathF.Max(MathF.Min(lowG, topG), .1f), 0f);
        return new DriverCapability(acceleration, deceleration, baseG, growth, top);
    }
}
