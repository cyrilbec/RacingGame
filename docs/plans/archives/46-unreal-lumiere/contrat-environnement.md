# Contrat — `ARacingEnvironment`

Lu par les prompts 04, 05, 09 et 10. Fichiers : `P/Source/RacingGame/RacingEnvironment.h` et `.cpp` (`P` = `src/clients/RacingGame.Client.Unreal`). Valeurs initiales : un prompt peut les régler sur planche, pas renommer.

## Rôle

Acteur créé par `ARacingGameMode::StartPlay` (toujours, même sans hôte). Il porte tout l'éclairage, détruit à son `BeginPlay` tout autre acteur `ADirectionalLight`, `ASkyLight`, `ASkyAtmosphere`, `AExponentialHeightFog` ou `AVolumetricCloud` du niveau, et tique en `TG_PostPhysics` en lisant `URacingHostSubsystem::GetLastView()`.

## Composants (mobiles)

| Membre | Type | Valeurs |
|---|---|---|
| `Sun` | `UDirectionalLightComponent` | 100 000 lux ; angle de source 0,5357° ; rotation tangage −48°, lacet 214,2°, roulis 0 ; lumière du soleil de l'atmosphère ; transmittance de l'atmosphère par pixel ; ombres actives |
| `Atmosphere` | `USkyAtmosphereComponent` | défauts du moteur |
| `SkyLight` | `USkyLightComponent` | capture en temps réel ; intensité 1 ; hémisphère bas non noir |
| `Fog` | `UExponentialHeightFogComponent` | densité 0,0053 ; décroissance en hauteur 0,02 ; Z = Z du départ (`rg_vehicle_info.spawn_position.z`) ; luminance de diffusion noire (couleur prise au ciel) ; brouillard volumétrique actif, distribution 0,6, distance 25 000 cm |
| `Post` | `UPostProcessComponent` | sans limites (`bUnbound`) ; illumination et reflets Lumen ; exposition par histogramme, EV100 mini 10, maxi 15,5, compensation 0, vitesse montée 3, descente 1,5 |

Direction vers le soleil attendue (contrôle) : `(0,5534 ; 0,3761 ; 0,7431)` à 1e-3 près, soit `−Sun->GetForwardVector()`. Elle reprend le soleil du client Godot (élévation 48°, azimut 34,2°).

## Météo (prompt 10)

Champs lus dans `rg_weather_view` : `cloud_cover01` (brut), `rain01` (lissé par l'hôte), `air_temperature_c`, `look.fog_density` (m⁻¹, vaut 1,06 / visibilité), `look.off_road_wetness`, `look.adjustment_saturation`. Les autres champs de `look` (soleil, ambiance, couleurs) valent 0 dans l'hôte natif : ne pas les lire.

| Grandeur | Formule |
|---|---|
| `Cover` | lissage de `cloud_cover01` : `Cover += (cible − Cover) · (1 − exp(−dt / 10))` ; première image : `Cover = cible` |
| `Excess` | `clamp((Cover − 0,2) / 0,8, 0, 1)` |
| Densité du brouillard | `clamp(10 · d, 0,002, 0,05)`, avec `d = look.fog_density` s'il est > 0, sinon 0,00053 |
| Saturation | `1,04 · lerp(1, s, 0,5)`, avec `s = look.adjustment_saturation` s'il est > 0, sinon 1 |
| `Heat` | `clamp((air_temperature_c − 18) / 17, 0, 1) · (1 − 0,8 · Excess) · (1 − clamp(off_road_wetness)) · (1 − clamp(rain01))` |

Le soleil garde son intensité : ce sont les nuages (prompt 09) qui l'occultent.

## Forçages (capture)

```cpp
/** NaN = pas de forçage. */
void SetOverrides(float CloudCover01, float Rain01, float Heat01);
/** « couverture=<Cover> pluie=<rain> brouillard=<densité> chaleur=<Heat> », 3 décimales. */
FString Describe() const;
```

Pluie forcée : `d = 1,06 / lerp(2000, 300, Rain01)` et `rain01 = Rain01` dans les formules. Avant le prompt 10, `SetOverrides` range les valeurs sans effet et `Describe` rend les valeurs par défaut.
