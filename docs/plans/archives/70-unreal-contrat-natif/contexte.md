# Chantier « unreal-contrat-natif » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Origine

Étude `docs/plans/archives/clients-affichage-seuls.html` (6 décembre 2026), solution D retenue. Ce plan bascule le client Unreal sur les vues publiées par le plan 68 et supprime les 25 règles qu'il recopiait de Godot.

## Fiche de cadrage

- Symptôme : Unreal recalcule ce que l'hôte publie désormais (plan 68) : `RacingWeather::Step`, intégrations de `RacingCarSurface`, formats et couleurs de `RacingHud`, formats et pages de `RacingDashboardLayouts`, budgets de `RacingTireEmissions`, masse des bouffées de `RacingSpray`, caméras de rejeu de `RacingReplayCameras`, capot et arrière fixes dans `RacingCarPawn` (60, 0, 120 cm).
- Réussi si : le client Unreal lit `rg_frame_view` v11 pour ces domaines et n'a plus ces calculs ; tests Unreal verts (le test « RacingGame.Replay.Cameras » devient un scénario de l'hôte au plan 68) ; en jeu sous Unreal (Porsche 992 Cup, Imola, sec puis pluie), HUD, écrans, surface, nuages, fumée, gerbes et caméras de rejeu identiques à Godot.
- Priorité : une seule source de règles, puis parité visuelle avec Godot, puis la durée.
- Hors périmètre : fonctions absentes d'Unreal (plan 71), scène statique (plan 69), nouvelles versions d'API (aucune : tout est en v14 depuis le plan 68).

## Faits établis (6 décembre 2026)

- Doublons relevés (inventaire C de l'étude) : `RacingEnvironment.cpp` 25-42 et 284-286 ; `RacingCarSurface.cpp` 15-77 ; `RacingCarWaterFilm.cpp` 50-60 ; `RacingHud.cpp` 139-425 ; `RacingDashboardScreen.cpp` 129-181 ; `RacingDashboardLayouts.cpp` 167-374 ; `RacingReplayCameras.cpp` 27-146 ; `RacingTireEmissions.cpp` 18-78, 162-266 ; `RacingSpray.cpp` 205-262 ; `RacingParticlePool.cpp` 10-18 (balistique : rendu, garde) ; `RacingRain.cpp` 117-134 ; `RacingCarWipers.cpp` 200-221 (balayage forcé de la planche : garde, outil de capture).
- Fonctions de l'API chargées par `FRacingHostApi` (RacingHostApi.h ~23-46, `Resolve` dans RacingHostApi.cpp ~40-74, contrôle de version et de taille ~75-79).
- Tests Unreal : `Source/RacingGame/Tests/*.cpp`, lancés par `./tools/unreal/test.ps1`.

## Décisions

- Pas de nouvelle version d'API : le plan 68 a mis `rg_host_set_body_bounds` et `replay_cameras` dans la v14.
- `-rgreplaycams=1` reste l'option de ligne de commande ; elle remplit `rg_host_options.replay_cameras`.
- La balistique des particules et le balayage forcé des balais pour la planche restent dans le client : rendu et outil de capture, pas règles de jeu.

## Points ouverts

- Question de périmètre du 6 décembre 2026 sans réponse : FMOD Studio sous Unreal, non traité ici.
