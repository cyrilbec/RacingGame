# Contrat : bloc `SkyView` de la vue commune

## Structure (`RacingGame.Host.Contract`, fichier neuf `FrameView.Sky.cs`)

```csharp
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct SkyView
{
    public byte Mode;                 // 0 = Actuel (rendu d'aujourd'hui), 1 = date et heure
    public Vector3 SunDirection;      // repère monde ISO, unitaire, de la scène vers le soleil ; mode 0 : zéro
    public float SunDisc;             // 0..1 ; mode 0 : 1
    public Vector3 SunTransmittance;  // relative à la référence 48° ; mode 0 : (1,1,1)
    public float SkyIlluminanceRel;   // mode 0 : 1
    public float ExposureOffsetEv;    // ≤ 0 ; mode 0 : 0
}
```

- `FrameView` : champ `public SkyView Sky;` ajouté **en fin de structure** ; `FrameView.CurrentVersion` passe de 16 à 17. En-tête natif régénéré : `dotnet run --project src/RacingGame.HeaderGenerator -c Release -- --write`.
- Chaque champ est lu par les deux clients (scénarios de frontière, remis au vert au prompt 08).

## Publication (`RacingGame.Host/SkyPublisher.cs`, `IFramePublisher`)

- Construit dans `GameHost` avec `SiteInfo?` (`SiteData.Load`) et le réglage `HostSettings.Time` au départ de la séance (mêmes points que `WeatherPublisher`, `GameHost.Tick.cs` l.19).
- Mode 1 seulement si `Time.Mode == Date` **et** site présent ; sinon mode 0 et, une fois par séance, journal `SITE absent <stageId>` si le site manque.
- Instant UTC calculé une fois au départ (`SiteClock.LocalToUtc`) ; chaque publication : `SolarEphemeris.Position` → `SkyGeometry.WorldDirection` → `SkyLightModel.Compute(élévation, altitude)`. Pas d'allocation par image (scénario zéro allocation existant si un modèle s'y prête).

## Scénarios (`SkyViewScenarios.cs`, nom de contrôle « vue du ciel »)

- Mode Actuel : bloc égal aux valeurs « mode 0 » ci-dessus.
- Road Atlanta, 2026-06-21 13:30 locale : `SunDirection.Z` = sin(élévation de `SolarEphemeris`) à 1e-5 ; `SunDisc` = 1.
- Spéciale sans `site.json` en mode Date : mode 0.
- Taille de `FrameView` = taille de l'en-tête natif (`--check` du générateur).
