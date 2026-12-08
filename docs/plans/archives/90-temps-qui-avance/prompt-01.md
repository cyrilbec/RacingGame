# Prompt 01 — Vérification au démarrage

Modèle : Sonnet, thinking medium

- Objectif : ce plan a été écrit avant l'exécution des plans 87 et 89 ; vérifier qu'il reste exécutable tel quel. Aucun code modifié.
- Vérifier :
  1. plans 87 et 89 archivés et fusionnés dans `main` ;
  2. noms présents : `SkyPublisher`, `SkyView` (champs de nuit du plan 89), `TimeSettings`, `SiteClock`, `SkyDriver.cs`, `RacingSky.cpp`, `MinimalHud.cs`, `RacingHud.cpp` ;
  3. format du rejeu (`ReplayConditions.cs`, `ReplayFile.cs`) : version, possibilité d'ajouter des champs en fin ; rejeu qui reconstruit les vues depuis les conditions ;
  4. `FrameView.CurrentVersion` et rang F+21 de `HostRenderSetting` libres ;
  5. retours d'essai des plans 87 et 89 (leurs `contexte.md` archivés) qui toucheraient l'exposition ou le ciel.
- Écart de nom : le noter. Écart de conception : `Bloqué (vérification : <liste>)`, à traiter par `/write-plan 90`.
- Scénarios : aucun.
- Critère de sortie : compte rendu avec les lignes « Acquis » proposées (noms exacts, versions).
