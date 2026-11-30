# Prompt 20 — Revue du diff

Modèle : Sonnet, thinking high

- Objectif et périmètre : relire `git diff main...HEAD` (hors `docs/plans/`), corriger ou signaler ; aucune fonctionnalité nouvelle.
  - Déplacements de calcul : transcription fidèle de `TireDeformationVisualizer`, `RainHudStatus`, `WeatherLookModel`, `RubberOverlayGeometry`, `VehicleBodyMotion` (mêmes formules, même ordre, mêmes unités ; signes de carrossage et des roues gauche et droite ; conversions de repère `EngineCoordinates` appliquées une fois).
  - Fils d'exécution : un seul écrivain par état partagé ; aucun verrou ajouté (grep `lock (` dans `src/RacingGame.Host`) ; calcul de la superposition de gomme hors du thread du moteur ; pas de lecture de tampon pendant son écriture.
  - Allocations : `Tick`, `TryDequeueEvent` et lectures de `HostSettings` à 0 octet ; aucun LINQ ni fermeture dans les chemins par image.
  - Fréquences par défaut des moteurs temps réel inchangées ; empreinte du solveur inchangée (`fingerprints/solver.json` non modifié).
  - Fuites de surface : types publics de `RacingGame.Host` exposant encore un type de `Physics`, `Session`, `Frontend`, `Controls`, `ForceFeedback`, `Audio` malgré le scénario (hors exception « plan 23 ») ; `internal` oubliés.
  - Comportement : rejeu, menus, caméra, essuie-glaces, pluie, gomme, dégâts : chaque comportement du client avant le plan est encore atteint (comparer aux usages supprimés du diff).
- Scénarios intouchables : ne pas modifier les scénarios « frontière : … », `FrameViewScenarios`, `SolverFingerprintScenarios` ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=frontière|host` ; fin de prompt : headless complet.
- Critère de sortie : compte rendu des erreurs corrigées et des points signalés ; scénarios verts.
