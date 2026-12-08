# Prompt 01 — Vérification au démarrage

Modèle : Sonnet, thinking medium

- Objectif : ce plan a été écrit avant l'exécution des plans 85 et 87, puis mis à jour le 2026-12-08 après une première vérification `Bloqué` ; vérifier qu'il reste exécutable tel quel. Aucun code modifié.
- Vérifier, dans l'ordre, par `git log`, `git grep` et lecture ciblée :
  1. plan 85 archivé et fusionné dans `main` ; plan 87 fusionné dans `main`, prompts 01 à 11 `Fait` (sa finalisation, prompt 12, peut rester `À faire` et son dossier non archivé) ;
  2. types et fichiers du plan 87 présents sous ces noms : `SkyView`, `SkyPublisher`, `SkyLightModel`, `SkyLightScenarios`, `LunarEphemeris`, `SiteData`, `SkyDriver.cs` (Godot), `RacingSky.cpp` (Unreal) ; valeurs `EvFloor`, `PerceptiveK` ;
  3. `FrameView.CurrentVersion` = 17 (attendu), et absence d'autre bloc ajouté depuis (oiseaux du plan 64 : non fusionné attendu ; fusionné = version suivante, pas un blocage) ;
  4. `HostRenderSetting` (`src/RacingGame.Host.Contract/HostRenderData.cs`) : dernier rang 41, rangs 42 à 46 libres, et API des réglages (choix à plusieurs valeurs possible) ;
  5. sonde A : aucune mesure attendue (retirée au plan 87) ; les plafonds de `contrat-eclairage-circuits.md` et les défauts du rang 43 sont des valeurs de départ, revues au prompt 12 : pas un écart ;
  6. adversaires : `OpponentState` et `VehicleStepResult` sans `BrakeLightOn` (attendu : le prompt 14 l'ajoute) ; seuil `_inputs.Brake > 0.06f` toujours dans `VehicleSimulator.Readout.cs` ;
  7. retours de l'essai du plan 87 éventuellement consignés dans son `contexte.md` archivé.
- Comparer chaque point aux contrats de ce plan. Écart de nom simple (renommage) : le noter dans le compte rendu, sans modifier les contrats. Écart de conception (champ absent, plafond incompatible, plan 85 non fusionné, version ou rang déjà pris) : `Bloqué (vérification : <liste>)`, à traiter par `/write-plan 89`.
- Scénarios : aucun.
- Critère de sortie : compte rendu avec les lignes « Acquis » proposées : noms exacts, version de `FrameView`, rangs 42 à 44 libres.
