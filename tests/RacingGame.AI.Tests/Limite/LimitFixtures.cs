using RacingGame.AI.Limit;

namespace RacingGame.AI.Tests.Limite;

/// <summary>Enveloppe de synthèse : 15 m/s² de virage, 12 de freinage, 6 d'accélération, un peu plus de virage au léger freinage ; angles proportionnels à la charge.</summary>
internal static class LimitFixtures
{
    public const float Lateral = 15f, Brake = 12f, Drive = 6f, LimitSteer = .06f, LimitSlip = -.04f;
    /// <summary>Part de la limite latérale à chaque niveau longitudinal.</summary>
    public static readonly float[] Shares = [.3f, .6f, .8f, 1f, 1.1f, 1.05f, 1f, .95f, .85f, .7f, .4f];

    public static LimitEnvelopeData Data()
    {
        float[] speeds = [10f, 40f, 80f];
        int nl = LimitEnvelope.Levels.Length, na = LimitEnvelope.LateralStations, cells = speeds.Length * nl;
        float[] steer = new float[cells * na], slip = new float[cells * na];
        for (int c = 0; c < cells; c++)
            for (int a = 0; a < na; a++) (steer[c * na + a], slip[c * na + a]) = (LimitSteer * a / (na - 1), LimitSlip * a / (na - 1));
        return new LimitEnvelopeData
        {
            SpeedsMps = speeds, BrakeMps2 = [Brake, Brake, Brake], DriveMps2 = [Drive, Drive, Drive], MaxSpeedMps = 80f, SteerRad = steer, SideslipRad = slip,
            LateralMps2 = [.. speeds.SelectMany(_ => Shares.Select(s => s * Lateral))], Pedal = [.. speeds.SelectMany(_ => LimitEnvelope.Levels)],
        };
    }

    public static LimitEnvelope Envelope() => new(Data());
}
