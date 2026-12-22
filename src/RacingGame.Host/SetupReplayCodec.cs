using System.Globalization;
using RacingGame.Physics.Setup;
using RacingGame.Session.Replay;

namespace RacingGame.Host;

/// <summary>
/// Réglage de garage dans <see cref="ReplayHeader.DriverParameters"/> (clés <c>setup.&lt;identifiant&gt;</c>) : le rejeu recalcule la voiture du
/// joueur, il lui faut donc le même réglage. Le format du fichier ne change pas ; un réglage d'origine n'ajoute rien et un fichier
/// ancien se relit à l'origine.
/// </summary>
internal static class SetupReplayCodec
{
    public const string KeyPrefix = "setup.";

    /// <summary>En-tête enrichi du réglage ; inchangé si c'est celui d'origine.</summary>
    public static ReplayHeader WithSetup(this ReplayHeader header, VehicleSetup? setup)
    {
        if (setup is null || setup.IsOrigin) return header;
        Dictionary<string, string> parameters = new(header.DriverParameters, StringComparer.Ordinal);
        foreach ((string id, double value) in setup.Values) parameters[KeyPrefix + id] = value.ToString("R", CultureInfo.InvariantCulture);
        return header with { DriverParameters = parameters };
    }

    /// <summary>Réglage de l'en-tête ; <see cref="VehicleSetup.Origin"/> s'il n'en contient pas.</summary>
    /// <exception cref="InvalidDataException">Valeur illisible : rejouer avec une autre voiture donnerait un tour faux.</exception>
    public static VehicleSetup Read(ReplayHeader header)
    {
        Dictionary<string, double> values = new(StringComparer.Ordinal);
        foreach ((string key, string text) in header.DriverParameters)
        {
            if (!key.StartsWith(KeyPrefix, StringComparison.Ordinal)) continue;
            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || !double.IsFinite(value))
                throw new InvalidDataException($"Replay incohérent : réglage « {key} » illisible.");
            values[key[KeyPrefix.Length..]] = value;
        }
        return VehicleSetup.Of(values);
    }
}
