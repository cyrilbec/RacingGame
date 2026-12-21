using System.Security.Cryptography;
using RacingGame.Physics.Weather;

namespace RacingGame.Session;

/// <summary>
/// Empreinte des conditions de départ d'une partie en réseau (contrat-fil.md, section 3) : météo (échelle de temps, puis clés), eau initiale et niveau
/// de gomme, en petit-boutiste, champs dans l'ordre de déclaration.
/// </summary>
public static class ConditionsFingerprint
{
    public static byte[] Compute(StageSetup stage, float rubberLevel)
    {
        ArgumentNullException.ThrowIfNull(stage);
        using MemoryStream stream = new();
        using (BinaryWriter w = new(stream))
        {
            WeatherTimeline weather = stage.Weather;
            w.Write(weather.TimeScale);
            w.Write(weather.Keys.Count);
            foreach (WeatherKey key in weather.Keys)
            {
                w.Write(key.TimeSeconds); w.Write(key.Intensity); w.Write(key.CloudCover01); w.Write(key.AirTemperatureC);
            }
            w.Write((byte)stage.InitialWater);
            w.Write(rubberLevel);
        }
        return SHA256.HashData(stream.ToArray());
    }
}

/// <summary>Signature du solveur : SHA-256 de la version du solveur, d'une barre verticale et de la signature du modèle physique, en UTF-8.</summary>
public static class SolverFingerprint
{
    public static byte[] Compute(string physicsModelSignature) =>
        SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Replay.ReplayHeader.CurrentSolverVersion + "|" + physicsModelSignature));
}
