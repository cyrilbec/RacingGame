# Prompt 01 — Vérification au démarrage

Modèle : Sonnet, thinking medium

- Objectif : ce plan a été écrit avant l'exécution des plans 85 et 87 ; vérifier qu'il reste exécutable tel quel. Aucun code modifié.
- Vérifier, dans l'ordre, par `git log`, `git grep` et lecture ciblée :
  1. plans 85 et 87 archivés et fusionnés dans `main` (`docs/plans/archives/`) ;
  2. types et fichiers du plan 87 présents sous ces noms : `SkyView`, `SkyPublisher`, `SkyLightModel`, `SkyLightScenarios`, `LunarEphemeris`, `SiteData`, `SkyDriver.cs` (Godot), `RacingSky.cpp` (Unreal) ; valeurs `EvFloor`, `PerceptiveK` ;
  3. `FrameView.CurrentVersion` actuel, et absence d'autre bloc ajouté depuis (oiseaux du plan 64 : fusionné ou non) ;
  4. `HostRenderSetting` : rangs F+18 à F+22 libres et API des réglages (choix à plusieurs valeurs possible) ;
  5. `docs/plans/etudes/heure-nuit-saisons-sondes.md`, section « Sonde A » : plafonds recommandés ;
  6. adversaires : entrée de frein disponible côté hôte (`OpponentPublisher`) ;
  7. retours de l'essai du plan 87 éventuellement consignés dans son `contexte.md` archivé.
- Comparer chaque point aux contrats de ce plan. Écart de nom simple (renommage) : le noter dans le compte rendu, sans modifier les contrats. Écart de conception (champ absent, plafond incompatible, plan 85 non fusionné, version ou rang déjà pris) : `Bloqué (vérification : <liste>)`, à traiter par `/write-plan 89`.
- Scénarios : aucun.
- Critère de sortie : compte rendu avec les lignes « Acquis » proposées : noms exacts, version de `FrameView`, plafonds de la sonde A, défauts de F+19 par moteur.
