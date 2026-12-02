# Prompt 07 — Documenter la présentation dans le README Host

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-redaction.md](contrat-redaction.md).

- **Objectif** : la doc de la présentation calculée par l'hôte vit dans `src/RacingGame.Host/README.md`, à côté de son code (`src/RacingGame.Host/Presentation/`).
- **À déplacer** depuis `src/RacingGame.Physics/README.md` :
  - la section « Pare-brise : gouttes simulées » (code : `Host/Presentation/WindscreenDrops*.cs`, `WindscreenFilm`, `WindscreenGlass`, `WindscreenAirflow`, `WindscreenWater`) ;
  - dans « Systèmes du tableau de bord », la partie sur `DashboardLightsEngine` (code : `Host/Presentation/DashboardLightsEngine.cs`).
  
  Le README Physics garde la publication par le solveur (`DashboardSignals` rempli dans `VehicleSimulator.Systems.cs`) et un lien vers la nouvelle section.
- **À ajouter** : une section `## Présentation (Host/Presentation)` dans le README Host. Elle donne une ligne par composant : `DriverBodyDynamics`, `KeychainPendulumDynamics`, `WindowNetDynamics`, `DashboardLightsEngine` et le pare-brise. On lit seulement les `/// <summary>` des types (grep), pas les corps.
- **Garde** : le nombre de valeurs est conservé pour l'ensemble des deux fichiers (contrat). Une ancre déplacée entraîne la correction de ses liens entrants.
- **Validation** : `python -I tools/check_docs.py` sort à 0. Pas de build.
- **Compte rendu** : sections déplacées, liens corrigés, décompte des nombres pour l'ensemble des deux fichiers.
- **Critère de sortie** : commit `docs(plan 32): prompt 07 présentation dans le README Host`.
