namespace RacingGame.Frontend.Settings;

/// <summary>Choix « Heure » du menu (<c>time-settings.json</c>) : moment actuel ou date et heure locale du circuit choisies.</summary>
public sealed record TimeSettingsFile
{
    public const string FileName = "time-settings.json";
    public const int MinutesStep = 5;
    public const int MaxMinutes = 1435;

    public static readonly int MinDayNumber = new DateOnly(2000, 1, 1).DayNumber;
    public static readonly int MaxDayNumber = new DateOnly(2099, 12, 31).DayNumber;
    /// <summary>Solstice d'été, 14 h 00.</summary>
    public static readonly int DefaultDayNumber = new DateOnly(2026, 6, 21).DayNumber;

    public static TimeSettingsFile Default { get; } = new();

    /// <summary>0 = Actuel, 1 = Date et heure choisies.</summary>
    public int Mode { get; init; } = 0;
    public int DayNumber { get; init; } = DefaultDayNumber;
    public int LocalMinutes { get; init; } = 840;
    /// <summary>Phares de la voiture : 0 automatiques, 1 toujours, 2 jamais.</summary>
    public int Headlights { get; init; } = 0;
    /// <summary>Multiplicateur du temps qui avance (×1 à ×60, valeurs de <see cref="Sky.SessionClock.Rates"/>) ; défaut 1.</summary>
    public int Rate { get; init; } = 1;
    /// <summary>Végétation : 0 selon la date, 1 feuillage actuel (été).</summary>
    public int Season { get; init; } = 0;

    public TimeSettingsFile Normalized() => this with
    {
        Mode = Math.Clamp(Mode, 0, 1),
        Headlights = Math.Clamp(Headlights, 0, 2),
        Season = Math.Clamp(Season, 0, 1),
        Rate = Array.IndexOf(Sky.SessionClock.Rates, Rate) >= 0 ? Rate : 1,
        DayNumber = Math.Clamp(DayNumber, MinDayNumber, MaxDayNumber),
        LocalMinutes = Math.Clamp((int)(Math.Round(LocalMinutes / (double)MinutesStep) * MinutesStep), 0, MaxMinutes),
    };

    public static TimeSettingsFile Load(string directory) =>
        SettingsFile.Read(directory, FileName, FrontendJsonContext.Default.TimeSettingsFile)?.Normalized() ?? Default;

    public bool Save(string directory) =>
        SettingsFile.Write(directory, FileName, Normalized(), FrontendJsonContext.Default.TimeSettingsFile);
}
