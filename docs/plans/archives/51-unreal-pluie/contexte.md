# Chantier « unreal-pluie » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

Suite du plan 46 (« Suite », point 3), écrit le 2026-12-04 avec les plans 49 à 55, sans nouveau cadrage (rendu d'abord, texte seul, Imola, Porsche 992 Cup).

## Fiche de cadrage

- **Symptôme** : sous la pluie, Unreal n'a que le ciel et la route (plan 49). Ni gouttes qui tombent, ni gerbes derrière les roues, ni brume de projection, ni fumée de pneus, ni gouttes ou essuyage sur le pare-brise, et les balais sont immobiles.
- **Réussi si** : planche `pluie` avec des traînées de pluie visibles autour de la caméra ; essai en jeu, Imola sous pluie forte : gerbes en arc et en jet, brume derrière la voiture, gouttes sur le pare-brise effacées au passage des balais en vue intérieure, fumée au blocage de roue.
- **Priorité** : rendu d'abord.
- **Hors périmètre** : pluie sur la carrosserie (plan 50), route mouillée (plan 49), gerbes des adversaires au-delà de ce que `spray_cars` donne déjà.

## Faits établis (2026-12-04)

- Godot : gouttes `Gameplay/RainParticles.cs` (chute 9 m/s, durée de vie 0,12 à 3,5 s, traînée = 1/40 s de mouvement) ; gerbes `Gameplay/SprayView.cs` (arc 3 000, jet 4 000 particules, brume 512 bouffées) ; émissions `Vehicle/VehicleTireEmissions.cs` (masses par particule : fumée 0,00015 kg, vapeur 0,002 kg, poussière 0,002 kg, l.20) ; pare-brise `Vehicle/WindscreenRain.cs`, `WindscreenWater.cs`, `WindscreenDropRaster.cs`, shaders `WindscreenGlass`, `WindscreenDrops` ; balais `Vehicle/VehicleWiper.cs`.
- API C déjà disponible : `weather.rain01`, `rain_rate_mm_per_hour`, `windscreen_spray_kg_per_m2_per_s`, `wipers` (`rg_wipers_view` : `blade_count`, `yaw_rad`, `drive_angles_rad`, `lift_rad`), `spray_cars[32]` (arc et jet en kg/s par roue, vitesse), `spray_puffs[512]` (position, rayon, profondeur optique, voiture), `tyres.emissions` (`rg_tire_emission_view` : fumée, vapeur, eau projetée, poussière, débris, vitesse d'éjection, surface).
- Nœuds du pare-brise et des balais : API version 4 (plan 50, `rg_vehicle_visual_info.windshield`, `wipers`).

## Options

| Option | Verdict |
|---|---|
| Niagara | Écartée pour ce plan : les systèmes Niagara ne se créent pas par script texte de façon fiable (modules non éditables en Python) ; contraire à la règle « texte seul » |
| **Particules sans état** : instances (`UInstancedStaticMeshComponent`), données par instance, mouvement calculé dans le shader (WPO) | Retenue : tout en C++ et en matériaux générés ; coût prévisible ; le CPU n'écrit une instance qu'à son émission |
| Particules CPU (positions écrites à chaque image) | Écartée : 10 000 particules × 60 i/s, coût CPU inutile |

## Pré-mortem

- Particules invisibles (bornes des instances, WPO hors du volume) → bornes élargies de `UInstancedStaticMeshComponent` (`SetBoundsScale` ou bornes fixes), test visuel au prompt 02.
- Gerbes « en plastique » (translucidité opaque, sans éclairage) → matériau translucide éclairé, atténué en profondeur (depth fade), opacité réglée sur planche.
- Pare-brise non aligné (UV, nœud) → motif de diagnostic au prompt 07.
- Coût → nombres maximaux par préréglage (prompt 08).

## Questions ouvertes

- Passage à Niagara plus tard, si l'utilisateur accepte des ressources faites dans l'éditeur.
