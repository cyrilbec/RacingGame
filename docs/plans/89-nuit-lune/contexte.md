# Chantier « nuit et lune » — contexte

Jamais lu par un prompt. Conception complète du chantier « heure, date, nuit et saisons » : `docs/plans/87-heure-date-ciel/contexte.md` (ou son archive).

## Faits établis (2026-12-07, avant exécution du plan 87)

- Godot : un `SpotLight3D` de phare par voiture du joueur (`VehicleView.Wheels.cs` l.252-255, sans ombre), feux stop en `OmniLight3D` (l.244-247, ancres `BrakeLightLeft/Right` l.178-179), état dans `VehicleView.cs` l.365-368. Adversaires : classe distincte `OpponentVehicleView.cs`, sans feux.
- Unreal : aucune lumière de voiture ; `BrakeLightOn` n'est lu que par le HUD. Joueur `ARacingCarPawn` (matériaux l.560-570, paramètres par image l.720-756) ; adversaires `ARacingOpponentPawn`. Émissifs de lentilles posés à l'import (`tools/unreal/rg_car_materials.py`, `import_content.py` l.746-748). Tableau de bord émissif (`RacingDashboard.cpp` l.53-112).
- Lumières de circuit : clé `lights` de `materials_look.json` (Long Beach, passages couverts), lues par Godot (`WorldEnvironmentBuilder.AddUnderpasses`) et Unreal (`rg_look_import.py` l.661). Aucun concept d'émissif de panneau ou de fenêtre.
- Réel : Daytona éclaire son anneau, pas l'intérieur du circuit routier ; Sebring, Road Atlanta et Imola sont sombres hors stands et paddock ; Long Beach a un éclairage urbain.

## Décisions

- 2026-12-07 : nuit perceptive (choix utilisateur) : lune renforcée (`MoonBoost` = 40), plancher d'exposition relevé à 5 EV100, émissifs compressés (`kE` = 0,35) ; constantes à calibrer à l'essai, une à la fois.
- 2026-12-07 : unités physiques des lumières (candela) dans le contenu ; Godot convertit par une constante (1 énergie = 59 300 lx, référence 48°), Unreal les prend telles quelles.
- 2026-12-07 : l'hôte classe les adversaires par distance à la caméra et marque les N plus proches comme sources de lumière réelles (N = réglage, défaut propre au moteur d'après la sonde A du plan 87).
- 2026-12-07 : lumières nocturnes dans un fichier neuf, `night_lights.json`, pour ne pas toucher `materials_look.json` (plans 85 et 86).
- 2026-12-07 : oiseaux posés la nuit si le plan 64 est fusionné (prompt 07).

## Budget

Cas courant (joueur et 5 adversaires visibles, sec) : ≤ +1,0 ms GPU par rapport au même circuit de jour ; pire cas (31 adversaires, pluie forte, Long Beach) : ≤ +2,5 ms ; cadences physique et FFB sans `AVERT`. Mesuré au prompt 12.
