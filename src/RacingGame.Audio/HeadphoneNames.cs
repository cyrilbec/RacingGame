namespace RacingGame.Audio;

/// <summary>Reconnaît un casque au nom que Windows donne au périphérique (« Casque (Realtek…) », « Headphones (…) »).</summary>
public static class HeadphoneNames
{
    private static readonly string[] Words = ["headphone", "headset", "earphone", "earbud", "airpods", "casque", "écouteur", "ecouteur", "kopfhörer", "auriculares", "cuffie"];

    public static bool Matches(string? device) => device is not null && Words.Any(w => device.Contains(w, StringComparison.OrdinalIgnoreCase));
}
