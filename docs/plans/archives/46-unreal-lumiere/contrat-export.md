# Contrat — export `rg_host_road_frame`

Lu par les prompts 01 et 05.

## Déclaration (`src/RacingGame.Host.Native/include/rg_host.h`, après `rg_host_display_mode`)

```c
/* Repere de route a une station (m). center : centre de la route, repere du moteur (Unreal : cm).
   forward : direction horizontale unitaire. Station hors bornes : calee sur la premiere ou la derniere section. */
RG_API int32_t rg_host_road_frame(rg_host* h, float station_m, rg_vec3* center, rg_vec3* forward);
```

- Rend 0, ou `RG_E_ARGUMENT` si `h`, `center` ou `forward` est NULL, si la poignée est libérée ou si `station_m` n'est pas fini.
- Valeur : `Host.Info.Stage.RoadFrameAt(station_m)` tel quel (`RoadFrameInfo.Center`, `RoadFrameInfo.Forward`), déjà converti dans le repère du moteur par `SessionInfoBuilder`.
- Utilisable dès `rg_host_create`, avant `rg_host_start`.
- Dix-huit exports ; `RG_API_VERSION` reste 2 (ajout sans changement de structure).

## Côté Unreal

- `FRacingHostApi` : membre `RoadFrame`, lié comme les autres (obligatoire).
- `bool URacingHostSubsystem::RoadFrame(float StationM, FVector& OutCenterCm, FVector& OutForward) const` : faux sans hôte ou si l'export rend une erreur.

## Scénario « natif : repère de route »

Pour `imola_2024`, avec `L = Info.Stage.RoadLengthMeters`, aux stations `0`, `0,25·L`, `0,5·L` et `L + 100` :

- chaque composante de `center` égale celle de `RoadFrameAt` à 1e-3 près, chaque composante de `forward` à 1e-6 près ;
- `|forward| = 1` à 1e-5 près ;
- `center` ou `forward` NULL, et station `NaN` : `RG_E_ARGUMENT`.
