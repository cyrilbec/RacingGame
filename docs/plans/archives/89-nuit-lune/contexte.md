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
- 2026-12-07 : l'hôte classe les adversaires par distance à la caméra et marque les N plus proches comme sources de lumière réelles (N = réglage, défaut propre au moteur ; valeurs de départ, mesurées au prompt 12).
- 2026-12-07 : lumières nocturnes dans un fichier neuf, `night_lights.json`, pour ne pas toucher `materials_look.json` (plans 85 et 86).
- 2026-12-07 : oiseaux posés la nuit si le plan 64 est fusionné (prompt 07).

## Faits établis (2026-12-08, vérification du prompt 01 : `Bloqué`)

- Sonde A jamais mesurée : retirée avec le prompt 09 du plan 87 (`docs/plans/87-heure-date-ciel/contexte.md` l.41) ; `tools/godot/measure_night_lights.gd` n'existe pas (seul modèle : `tools/godot/measure_windscreen_gpu.gd`).
- Freins des adversaires : `OpponentState` (`src/RacingGame.Session/OpponentState.cs`) et `VehicleStepResult` (`src/RacingGame.Physics/Contracts/IVehicleStepSource.cs`) n'ont pas de feu stop ; seul le joueur a `Dynamics.BrakeLightOn` (`FrameViewBuilder.cs` l.198). Seuil `_inputs.Brake > 0.06f` dans `VehicleSimulator.Readout.cs` l.107 ; `ReadStepResult` l.53-66.
- `HostRenderSetting` s'arrête au rang 41 (37 et 38 réservés) ; `FrameView.CurrentVersion` = 17 ; plan 64 (oiseaux) non fusionné.
- Plan 87 : prompts 01 à 11 faits et fusionnés dans `main` ; sa finalisation (prompt 12) reste à faire, dossier non archivé.

## Décisions (mise à jour du 2026-12-08, sans question à l'utilisateur : option la plus simple)

- Rangs absolus au lieu de `F+n` : F+18 = 42 (Ombres des phares), F+19 = 43 (Lumières des adversaires), F+20 = 44 (Éclairage des circuits) ; F+21 = 45 et F+22 = 46 restent réservés aux plans 90 et 91 (leur notation `F+21`, `F+22` se lit avec F+18 = 42).
- Version : `FrameView.CurrentVersion` 17 → 18, un seul relèvement au prompt 07 pour `SkyView` et `LampsView`. Si le plan 64 est fusionné avant, renumérotation à la fusion par le second arrivé (règle du plan 87).
- Sonde A non refaite à part : les plafonds (128 sources Unreal, 48 visibles Godot, 4 ombres par circuit) et les défauts de F+19 (Godot 8, Unreal 16) sont des valeurs de départ non mesurées ; le prompt 12 les mesure, en écrivant lui-même `tools/godot/measure_night_lights.gd` (modèle `measure_windscreen_gpu.gd`) et en mesurant Unreal par `gpu_ms` de `RacingCapture.cpp`, puis les confirme ou les abaisse. Le prompt 12 passe en Sonnet medium.
- MegaLights (Unreal) désactivé au prompt 11, faute de mesure ; le prompt 12 le mesure activé et désactivé et ne l'active que si c'est lui qui fait tenir le budget.
- Feu stop des adversaires : prompt 14 neuf (Haiku medium, vague 1), champ `BrakeLightOn` ajouté à `VehicleStepResult` et `OpponentState`, même seuil 0,06 ; le prompt 07 en dépend. Aucun calcul de physique changé, empreintes intactes ; banc couvert par le prompt 12.
- Prompt 01 : plan 87 accepté s'il est fusionné (prompts 01 à 11 faits) même non archivé ; points sonde A, frein et rangs remplacés par des contrôles de l'état décrit ci-dessus. À relancer après fusion de cette mise à jour.

## Budget

Cas courant (joueur et 5 adversaires visibles, sec) : ≤ +4,0 ms GPU (initialement +1,0 ms ; assoupli, décision de l'utilisateur après mesure (prompt 12) : même sans lumière d'adversaire la nuit coûte +1,6 ms, les lumières d'adversaire 0,35 à 0,55 ms chacune ; Unreal MegaLights désactivé) par rapport au même circuit de jour ; pire cas (31 adversaires, pluie forte, Long Beach) : ≤ +2,5 ms ; cadences physique et FFB sans `AVERT`. Mesuré au prompt 12.
