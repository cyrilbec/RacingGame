using System.Globalization;
using System.Numerics;
using RacingGame.AI;
using RacingGame.Session;

namespace RacingGame.Harness;

/// <summary>Trace des contacts et des pertes d'une course (qui, où, à quelle vitesse, dans quel mode), pour en chercher la cause : <c>--ai-race-report --trace</c>.</summary>
public sealed partial class IaCourseScenarios
{
    /// <summary>Une voiture au moment d'un contact ou d'une perte. <paramref name="Car"/> : 0 le joueur, puis les IA (indice + 1).</summary>
    public readonly record struct CarMoment(int Car, double LapStation, float Lateral, float Speed, float OffLine, float Shift, RacecraftMode Mode, bool Recovering)
    {
        public override string ToString() => string.Create(CultureInfo.InvariantCulture,
            $"{(Car == 0 ? "joueur" : "IA" + Car)} [s {LapStation:0} m, lat {Lateral:0.0}, {Speed * 3.6f:0} km/h, ligne {OffLine:0.0}/{Shift:0.0}, {Mode}{(Recovering ? ", recule" : "")}]");
    }

    /// <summary>Un évènement de la course : contact d'une paire (<paramref name="Other"/> présent) ou première perte de contrôle d'une voiture.</summary>
    /// <param name="Along">Écart de <paramref name="Other"/> à <paramref name="Car"/> le long de la route, en mètres.</param>
    /// <param name="Before">Les cinq secondes qui précèdent, une ligne tous les 0,25 s (<c>--trace</c>).</param>
    public sealed record CourseEvent(double Seconds, CarMoment Car, CarMoment? Other, double Along, IReadOnlyList<string> Before)
    {
        public bool InvolvesPlayer => Car.Car == 0 || Other is { Car: 0 };
    }

    /// <summary>La paire la plus proche, dans le repère de chacune : celle du contact que le pas vient de compter.</summary>
    private static (int A, int B) ClosestPair(PublishedStep step, int cars)
    {
        const float Length = 4.5f, Width = 1.9f;
        (int, int) best = (-1, -1);
        float least = 1.6f;
        for (int a = 0; a < cars; a++)
        {
            Vector3 from = a == 0 ? step.Vehicle.State.PositionMeters : step.Opponents[a - 1].PositionMeters;
            Quaternion facing = Quaternion.Conjugate(a == 0 ? step.Vehicle.State.Orientation : step.Opponents[a - 1].Orientation);
            for (int b = 0; b < cars; b++)
            {
                if (a == b) continue;
                Vector3 to = Vector3.Transform((b == 0 ? step.Vehicle.State.PositionMeters : step.Opponents[b - 1].PositionMeters) - from, facing);
                float apart = MathF.Max(MathF.Abs(to.X) / Length, MathF.Abs(to.Y) / Width);
                if (apart < least) (least, best) = (apart, (Math.Min(a, b), Math.Max(a, b)));
            }
        }
        return best;
    }
}
