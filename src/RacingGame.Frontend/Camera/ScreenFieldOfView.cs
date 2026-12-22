namespace RacingGame.Frontend;

/// <summary>
/// Champ de vision réel d'un écran vu de l'œil : 2·atan(h / 2d). Les dimensions d'un écran viennent de sa diagonale et de son rapport
/// largeur sur hauteur. Le champ de vision de la vue est vertical : il ne dépend que de la hauteur de l'écran et de la distance de l'œil.
/// Triple écran : l'angle des écrans latéraux (par rapport à l'écran central) qui les rend perpendiculaires à l'œil est donné pour information ;
/// le champ vertical est celui d'un écran.
/// </summary>
public static class ScreenFieldOfView
{
    private const float CentimetersPerInch = 2.54f;

    /// <summary>Hauteur de l'écran, en cm, d'après sa diagonale en pouces et son rapport largeur sur hauteur.</summary>
    public static float HeightCm(float diagonalInches, float aspect) =>
        diagonalInches * CentimetersPerInch / MathF.Sqrt(1f + aspect * aspect);

    public static float WidthCm(float diagonalInches, float aspect) => HeightCm(diagonalInches, aspect) * aspect;

    /// <summary>Angle sous lequel l'œil, à <paramref name="distanceCm"/>, voit <paramref name="sizeCm"/> : 2·atan(taille / 2d), en degrés.</summary>
    public static float AngleDegrees(float sizeCm, float distanceCm) =>
        2f * MathF.Atan(sizeCm / (2f * distanceCm)) * (180f / MathF.PI);

    /// <summary>Champ de vision vertical, en degrés, d'un écran de hauteur <paramref name="heightCm"/> vu de <paramref name="distanceCm"/>.</summary>
    public static float VerticalDegrees(float heightCm, float distanceCm) => AngleDegrees(heightCm, distanceCm);

    /// <summary>Champ de vision horizontal de tout le dispositif (un écran, ou trois écrans bout à bout à l'angle idéal), en degrés.</summary>
    public static float HorizontalDegrees(float widthCm, float distanceCm, int screenCount) =>
        screenCount == 3 ? 3f * AngleDegrees(widthCm, distanceCm) : AngleDegrees(widthCm, distanceCm);

    /// <summary>
    /// Angle d'ouverture des écrans latéraux d'un triple écran par rapport à l'écran central (0 = coplanaires) pour qu'ils soient
    /// perpendiculaires à l'œil : l'angle sous lequel on voit un écran. Indicatif : dépend de l'écartement réel des écrans.
    /// </summary>
    public static float TripleSideAngleDegrees(float widthCm, float distanceCm) => AngleDegrees(widthCm, distanceCm);

    /// <summary>Champ de vision vertical d'après la diagonale, le rapport, la distance de l'œil ; 0 si une entrée est invalide.</summary>
    public static float VerticalDegreesOf(float diagonalInches, float aspect, float distanceCm)
    {
        if (!(diagonalInches > 0f) || !(aspect > 0f) || !(distanceCm > 0f)) return 0f;
        return VerticalDegrees(HeightCm(diagonalInches, aspect), distanceCm);
    }
}
