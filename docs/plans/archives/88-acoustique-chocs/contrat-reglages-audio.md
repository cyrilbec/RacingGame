# Contrat — réglages audio

Fichier utilisateur `audio.json`, dans le dossier des réglages de l'hôte (celui de `WeatherSettings`). Aucun menu, aucun code client.

```csharp
namespace RacingGame.Frontend.Settings;
public sealed record AudioSettings(
    bool ReverbEnabled = true,
    bool WheelImpactsEnabled = true,
    bool BodyImpactsEnabled = true,
    float ImpactVolumeDb = 0f)          // borné à [-24, +6] à la lecture ; non fini → 0
{
    public static AudioSettings Default { get; } = new();
    public static AudioSettings Load(string directory);   // absent, illisible ou invalide → Default, sans exception
    public void Save(string directory);
    public float ImpactGain => MathF.Pow(10f, Math.Clamp(ImpactVolumeDb, -24f, 6f) / 20f);
}
```

- JSON en camelCase (`reverbEnabled`, `wheelImpactsEnabled`, `bodyImpactsEnabled`, `impactVolumeDb`), champs inconnus ignorés, champ absent = valeur par défaut. Sérialisation par `FrontendJsonContext` (source generator), comme `WeatherSettings`.
- `HostSettings.Audio` (propriété, chargée paresseusement comme `Weather`) rend l'`AudioSettings` courant.
- `AudioRuntime.Settings` (`AudioSettings`, `init` ou propriété) : lu par le runtime à chaque `Update`. Valeur par défaut : `AudioSettings.Default`.
- Rôle des interrupteurs (appliqués par les prompts 06, 07 et 11) :
  - `WheelImpactsEnabled = false` : aucun choc de roue n'est déclenché dans la synthèse.
  - `BodyImpactsEnabled = false` : ni choc de carrosserie (modal et échantillons) ni frottement.
  - `ReverbEnabled = false` : DSP de réverbération en bypass.
  - `ImpactGain` multiplie l'amplitude des chocs de roue, de carrosserie, des échantillons et du frottement.
