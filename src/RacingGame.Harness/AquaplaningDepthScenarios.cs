using RacingGame.Physics;
using System.Globalization;
using RacingGame.Physics.Components.Systems;

namespace RacingGame.Harness;

/// <summary>
/// The lift λ must grade with the water depth between 0.1 and 2.5 mm (new tyre, 200 kPa, 150 km/h, 0.4 mm of grooves),
/// instead of saturating as soon as the effective film passes <c>FullLiftDepthMeters</c>.
/// </summary>
public static class AquaplaningDepthScenarios
{
    private const float Kph = 1f / 3.6f, Pressure = 200f, Speed = 150f * Kph, Evacuation = .0004f, MinGap = .03f;
    private static readonly CultureInfo C = CultureInfo.InvariantCulture;

    public static void Verify()
    {
        float l05 = Aquaplaning.Lift(.0005f, Pressure, Speed, Evacuation, 1f);
        float l10 = Aquaplaning.Lift(.0010f, Pressure, Speed, Evacuation, 1f);
        float l25 = Aquaplaning.Lift(.0025f, Pressure, Speed, Evacuation, 1f);
        Console.WriteLine(string.Create(C, $"  λ à 150 km/h, 200 kPa, sculptures 0,4 mm : 0,5 mm {l05:F4} ; 1,0 mm {l10:F4} ; 2,5 mm {l25:F4}"));

        Require(Aquaplaning.Lift(0f, Pressure, Speed, Evacuation, 1f) == 0f, "hauteur nulle : λ = 0 au bit près");
        Require(l05 < 1f && l10 < 1f && l25 < 1f, $"λ reste strictement inférieur à 1 aux trois hauteurs ({l05:F4} ; {l10:F4} ; {l25:F4})");
        Require(l10 - l05 >= MinGap, $"λ(1,0 mm) − λ(0,5 mm) = {l10 - l05:F4}, attendu au moins {MinGap}");
        Require(l25 - l10 >= MinGap, $"λ(2,5 mm) − λ(1,0 mm) = {l25 - l10:F4}, attendu au moins {MinGap} (saturation de λ)");
    }

    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
