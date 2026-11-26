namespace RacingGame.Controls;

public enum AxisCalibrationKind { Steering, Pedal }

/// <summary>Left-positive steering or a unipolar pedal, expressed in the input's raw units.</summary>
public sealed record AxisCalibration(
    AxisCalibrationKind Kind, float First, float Center, float Last, float StartDeadzone, float EndDeadzone, bool Inverted)
{
    private const double MinimumTravelFraction = 0.005d;

    public static AxisCalibration Steering(float left, float center, float right,
        float centerDeadzone = 0f, float endDeadzone = 0f, bool inverted = false) =>
        new(AxisCalibrationKind.Steering, left, center, right, centerDeadzone, endDeadzone, inverted);

    public static AxisCalibration Pedal(float rest, float full, float restDeadzone = 0.02f, float endDeadzone = 0f) =>
        new(AxisCalibrationKind.Pedal, rest, rest, full, restDeadzone, endDeadzone, false);

    public string? Validate(InputElement? element = null)
    {
        if (!Enum.IsDefined(Kind) || !float.IsFinite(First) || !float.IsFinite(Center) || !float.IsFinite(Last))
            return "Les points de calibration doivent être des valeurs finies.";
        if (!float.IsFinite(StartDeadzone) || !float.IsFinite(EndDeadzone) ||
            StartDeadzone < 0f || EndDeadzone < 0f || StartDeadzone + EndDeadzone >= 1f)
            return "Les zones mortes doivent laisser une partie de la course utilisable.";
        if (element is not null && (element.Kind != InputKind.Axis || !double.IsFinite(element.Span) || element.Span <= 0d))
            return "La plage brute de cet axe est indisponible.";
        if (element is not null && (!InRange(First, element) || !InRange(Last, element) ||
            (Kind == AxisCalibrationKind.Steering && !InRange(Center, element))))
            return "Un point de calibration se trouve hors de la plage de cet axe.";
        if (Kind == AxisCalibrationKind.Steering &&
            (Center <= MathF.Min(First, Last) || Center >= MathF.Max(First, Last)))
            return "Le centre doit se trouver entre les deux butées.";
        if (Kind == AxisCalibrationKind.Pedal && Inverted)
            return "Le sens de cette commande est défini par les points de repos et de fin de course.";

        double minimumTravel = (element?.Span ?? 0d) * MinimumTravelFraction;
        if (First == Last || Math.Abs((double)Last - First) < minimumTravel ||
            (Kind == AxisCalibrationKind.Steering &&
                (Math.Abs((double)Center - First) < minimumTravel || Math.Abs((double)Last - Center) < minimumTravel)))
            return "La course mesurée est insuffisante.";
        return null;
    }

    public float Normalize(float raw)
    {
        float usableTravel = 1f - StartDeadzone - EndDeadzone;
        if (!float.IsFinite(raw) || !(usableTravel > 0f)) return 0f;
        if (Kind == AxisCalibrationKind.Pedal)
        {
            double travel = ((double)raw - First) / ((double)Last - First);
            return ApplyDeadzone(travel, usableTravel);
        }

        bool isLeft = First < Last ? raw < Center : raw > Center;
        float endpoint = isLeft ? First : Last;
        double fraction = ((double)raw - Center) / ((double)endpoint - Center);
        return ApplyDeadzone(fraction, usableTravel) * (isLeft != Inverted ? 1f : -1f);
    }

    private float ApplyDeadzone(double fraction, float usableTravel) =>
        double.IsFinite(fraction) ? (float)Math.Clamp((fraction - StartDeadzone) / usableTravel, 0d, 1d) : 0f;

    private static bool InRange(float raw, InputElement element) => raw >= element.Minimum && raw <= element.Maximum;
}
