# Contrat — correspondance Unreal → vues de l'hôte

Lu par les prompts 01 à 05. Chemins sous `src/clients/RacingGame.Client.Unreal/Source/RacingGame/`. Champs C : `src/RacingGame.Host.Native/include/rg_frame_view.h` (généré, v11 ; noms en snake_case des champs C# de `FrameView`).

| Code Unreal à remplacer (lignes ~) | Lire à la place | Garder dans le client |
|---|---|---|
| `RacingHud.cpp` 139-190 (format du chrono, rapport, couleurs des pneus, bandes), 259-322 et 370-425 (lignes d'état, usure, volant, pédales) | `view.hud` : textes, `fuel_color`, `steering_fraction`, `tire_tiles`, `tire_bands`, `replay_*` | dessin Canvas, positions, polices |
| `RacingDashboardScreen.cpp` 129-136 (pagination), 170-181 (formats) ; `RacingDashboardLayouts.cpp` 136-184, 206-222, 260-271, 291-292, 310-374 | `view.dash_screen` : `page`, `page_count`, `slots[DashSlot]`, `delta_seconds` | tracé des mises en page `gt3` et `lapTimer` |
| `RacingCarSurface.cpp` 15-77 ; `RacingCarWaterFilm.cpp` 50-60 | `view.surface` (`spray`… `rubber`, `disc_glow`, `water_film`) | paramètres de matériaux |
| `RacingEnvironment.cpp` 25-42 (`RacingWeather::Step`), 284-286 (dérive) | `view.weather_fx` : `cloud_offset_meters`, `cloud_cover01`, `heat_haze01` | réglage des composants (nuages, brouillard, post) |
| `RacingRain.cpp` 117-134 | `view.weather_fx` : `rain_amount01`, `rain_lifetime_seconds`, `rain_streak_meters`, `camera_air_velocity` | bassin de particules |
| `RacingTireEmissions.cpp` 18-78, 162-210, 252-266 | `view.effects.spawns`, `view.effects.styles` | instances, matériaux, forçage `-TireSmoke` |
| `RacingSpray.cpp` 236-262 | `view.effects.spray_puff_spawn` | brume, opacité à l'écran (205-209, rendu) |
| `RacingReplayCameras.cpp` 27-146 et son test | `view.camera` (pose, `fov_degrees`, `replay_shot`) ; option `replay_cameras` | application de la pose à la caméra |
| `RacingCarPawn.cpp` 686-701 (capot et arrière fixes) | `rg_host_set_body_bounds` avec la boîte de carrosserie déjà calculée (boîte de carrosserie déjà calculée (champ BodyBoxModelCm de RacingCarPawn)), avant `rg_host_start` | ancrages de l'œil et des rétroviseurs (`rg_host_set_anchors`) |

- Ajouter chaque fonction nouvellement appelée à la structure d'API hôte C++ (fichier RacingHostApi.h, pointeur dans le `.h`, `Resolve` dans le `.cpp`).
- Après la bascule d'un domaine, aucune constante de règle de ce domaine ne reste dans le fichier (grep des valeurs de `docs/plans/archives/68-coeur-presentation-image/contrat-cas.md`).
