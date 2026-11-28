# Contrat — météo

Lu par les prompts 01, 03, 06, 07, 09, 10. Un prompt peut ajouter des membres, pas renommer ni changer ceux-ci.

## Physique (`src/RacingGame.Physics/Weather/`, créés par le prompt 01)

```csharp
namespace RacingGame.Physics.Weather;

/// Clé de chronologie, en temps météo (s). Intensity : 0 (sec) à 100.
public readonly record struct WeatherKey(double TimeSeconds, float Intensity, float CloudCover01, float AirTemperatureC);

public readonly record struct WeatherSample(float Intensity, float RainRateMmPerH, float CloudCover01, float AirTemperatureC);

public sealed class WeatherTimeline
{
    public WeatherTimeline(IReadOnlyList<WeatherKey> keys, double timeScale = 1); // clés triées, au moins une ; ArgumentException sinon
    public static WeatherTimeline Dry { get; }        // une clé (0, 0, 0,2, 20 °C)
    public IReadOnlyList<WeatherKey> Keys { get; }
    public double TimeScale { get; }                  // temps météo = temps simulé × TimeScale (1, 5 ou 20 au menu)
    public bool IsDry { get; }                        // toutes les intensités nulles
    /// Sans allocation : smoothstep entre deux clés, constante avant la première et après la dernière.
    public WeatherSample Evaluate(double simulatedSeconds);
}

public static class RainIntensity
{
    /// 0 → 0 ; I ∈ ]0, 100] → 0,2 + 79,8 · (I / 100)² mm/h.
    public static float ToMillimetersPerHour(float intensity);
}

public enum WeatherPreset : byte { Dry, Constant, PassingShower, SettlingRain, Drying, Random }

public static class WeatherPresets
{
    /// intensity : préréglage Constant ; seed : Random (générateur propre, xorshift, pas System.Random).
    public static WeatherTimeline Create(WeatherPreset preset, float intensity, uint seed, double timeScale);
}
```

## Préréglages (temps météo, valeurs initiales)

| Préréglage | Chronologie |
|---|---|
| `Dry` | intensité 0, nuages 0,2 |
| `Constant` | intensité choisie (1 à 100), nuages 0,6 + 0,4 · I/100 |
| `PassingShower` | sec 5 min, montée à 60 en 3 min, palier 8 min, retour à 0 en 4 min, nuages 0,9 puis 0,5 |
| `SettlingRain` | 10 → 70 en 20 min, nuages 0,8 → 1 |
| `Drying` | 40 → 0 en 2 min, nuages 0,9 → 0,3 en 20 min ; état initial de piste conseillé : `Wet` |
| `Random` | épisodes secs (moyenne 12 min) et pluvieux (moyenne 8 min, pic tiré entre 15 et 90), transitions de 2 à 6 min, 2 h de chronologie |

Température de l'air : 18 °C sec, − 0,06 °C par point d'intensité.

## Session et rejeu

- `StageSetup` expose `WeatherTimeline Weather` (défaut `Dry`) et `InitialTrackWater InitialWater` (défaut `Dry`, type défini dans [contrat-eau.md](contrat-eau.md)) ; prompt 06.
- `SimulationSetup` reçoit l'environnement : `EnvironmentConfig.AmbientTemperatureC` = température de l'air à t = 0.
- Rejeu : clés, `TimeScale` et `InitialWater` dans l'en-tête ; un rejeu sans ces champs est sec. Version du format incrémentée seulement si l'en-tête l'exige (voir `docs/replay.md`).
