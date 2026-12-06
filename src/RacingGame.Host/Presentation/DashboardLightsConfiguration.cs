namespace RacingGame.Host.Presentation;

public readonly record struct DashboardColor(float R, float G, float B)
{
    public static DashboardColor White => new(1f, 1f, 1f);

    public static bool TryParse(string? text, out DashboardColor color)
    {
        color = White;
        if (text is null || text.Length is not (4 or 7) || text[0] != '#') return false;
        string hex = text.Length == 4 ? string.Concat(text[1], text[1], text[2], text[2], text[3], text[3]) : text[1..];
        if (!int.TryParse(hex, System.Globalization.NumberStyles.HexNumber,
                System.Globalization.CultureInfo.InvariantCulture, out int value)) return false;
        color = new DashboardColor(((value >> 16) & 255) / 255f, ((value >> 8) & 255) / 255f, (value & 255) / 255f);
        return true;
    }
}
