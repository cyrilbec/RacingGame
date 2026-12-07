# Contrat : horloge du site et éphéméride (`RacingGame.Frontend/Sky/`)

Code pur, `double`, sans allocation par appel, sans dépendance au moteur. Azimut en degrés depuis le nord, sens horaire (0 N, 90 E) ; élévation en degrés, apparente (réfraction comprise).

## Signatures

```csharp
namespace RacingGame.Frontend.Sky;
public readonly record struct SiteInfo(double LatitudeDeg, double LongitudeDeg, double AltitudeM, string TimeZoneId, double NorthBearingOfXDeg);
public static class SiteData { public static SiteInfo? Load(IContentStore store, string stageId); } // site.json via SceneJson.Open ; absent ou illisible : null
public static class SiteClock {
    public static TimeZoneInfo Zone(string ianaId);                       // FindSystemTimeZoneById ; inconnu : exception
    public static DateTime LocalToUtc(DateOnly date, int localMinutes, TimeZoneInfo zone, out bool daylightSaving, out int utcOffsetMinutes);
}
public static class SolarEphemeris { public static (double AzimuthDeg, double ElevationDeg) Position(DateTime utc, double latDeg, double lonDeg); }
public static class LunarEphemeris {
    public static (double AzimuthDeg, double ElevationDeg, double DistanceKm) Position(DateTime utc, double latDeg, double lonDeg);
    public static (double PhaseAngleDeg, double IlluminatedFraction) Phase(DateTime utc);
}
public static class SkyGeometry { public static Vector3 WorldDirection(double azimuthDeg, double elevationDeg, double northBearingOfXDeg); } // formule de contrat-site.md, normalisé
```

`IContentStore` : le type déjà passé à `SceneJson.Open` (le reprendre tel quel).

## Algorithmes

- Temps : JD depuis l'UTC (Meeus 7.1) ; TT = UT + 69 s (ΔT constant).
- Soleil : Meeus ch. 25, méthode de faible précision (L0, M, C, λ apparente, ε corrigée) ; temps sidéral moyen de Greenwich (Meeus 12.4) ; coordonnées horizontales (Meeus 13.5, 13.6) ; réfraction de Sæmundsson (Meeus 16.4), `R = 1.02 / tan(h + 10.3/(h + 5.11))` minutes d'arc, appliquée pour `h > −1°`.
- Lune : Meeus ch. 47, termes des tables 47.A et 47.B dont |coefficient| ≥ 0,01° en longitude et latitude et ≥ 500 km en distance ; parallaxe : `h_topo = h − asin(6378.14/Δ)·cos h` ; puis réfraction comme le soleil.
- Phase : Meeus 48.2–48.4 (élongation, angle de phase `i`, `k = (1 + cos i)/2`).
- `LocalToUtc` : heure inexistante → +60 min ; heure ambiguë → occurrence en heure d'été.

## Cas de référence (scénarios du prompt 02)

| Cas | Entrée | Attendu | Tolérance |
|---|---|---|---|
| GMST | 1987-04-10 0 h UT | 13 h 10 min 46,3668 s | 0,1 s |
| Soleil Meeus 25.a | 1992-10-13 0 h TT | δ = −7,78507° | 0,01° |
| Lune Meeus 47.a | 1992-04-12 0 h TT | λ 133,162655°, β −3,229126°, Δ 368 409,7 km | 0,05°, 0,05°, 300 km |
| Phase Meeus 48.a | 1992-04-12 0 h TT | k = 0,6786 | 0,005 |
| Nouvelle lune Meeus 49.a | 1977-02-18 03:37:40 TT | k < 0,001 | — |
| Pleine lune (éclipse) | 2026-03-03 11:33 UTC | k > 0,995 | — |
| Daytona, 21 juin 2026 | max entre 12 h et 15 h locales | élévation 84,25° | 0,15° |
| Daytona, 21 juin 2026 | lever (élévation apparente = 0) | entre 06:20 et 06:35 EDT | — |
| Imola, 21 déc. 2026 | max de la journée | 22,2° | 0,15° |
| New York, 2026-03-08 02:30 | `LocalToUtc` | 07:30 UTC, DST vrai, −240 | exact |
| New York, 2026-11-01 01:30 | `LocalToUtc` | 05:30 UTC, DST vrai, −240 | exact |
| Rome, 2026-03-29 02:30 | `LocalToUtc` | 01:30 UTC, DST vrai, +120 | exact |
| Los Angeles, 2026-01-15 12:00 | `LocalToUtc` | 20:00 UTC, DST faux, −480 | exact |
| `WorldDirection(90, 0, 90)` | | (1, 0, 0) | 1e-6 |
| `WorldDirection(0, 0, 90)` | | (0, 1, 0) | 1e-6 |
| `WorldDirection(x, 90, a)` | | (0, 0, 1) | 1e-6 |

Les cas Meeus en TT appellent les fonctions internes en temps dynamique (exposées `internal`, `InternalsVisibleTo` du projet headless si absent).
