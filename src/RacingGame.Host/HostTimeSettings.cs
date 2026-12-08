namespace RacingGame.Host;

/// <summary>Moment du rendu : l'instant présent, ou une date et une heure locale du circuit choisies.</summary>
public enum HostTimeMode : byte { Current = 0, Date = 1 }

/// <summary>Réglage « Heure » : <paramref name="DayNumber"/> = <c>DateOnly.DayNumber</c>, <paramref name="LocalMinutes"/> = minutes depuis minuit (0 à 1435, pas de 5).</summary>
public sealed record TimeSettings(HostTimeMode Mode, int DayNumber, int LocalMinutes, HostHeadlightsMode Headlights = HostHeadlightsMode.Auto);
