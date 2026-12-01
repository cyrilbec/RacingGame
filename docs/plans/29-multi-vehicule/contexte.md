# Chantier « multi-véhicule » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Origine

Point 4.10 de l'audit d'architecture du 2026-12-01. L'ambition retenue par l'utilisateur est le **multijoueur en ligne**. Ce plan en pose les fondations locales ; le transport réseau sera un plan ultérieur.

## Faits établis (2026-12-01)

- **Tout est figé à une voiture** : `PhysicsSession` (l.52-86), `RealtimePhysicsLoop` (une session, un spawn, l.29-37), `PublishedStep`, `DriverObservation`, `FrameView`, `SessionInfo.Vehicle`, `GameHost._loop` et `_definition`, `RacingGameRoot._car`.
- **État de piste** :
  - `TrackWaterState` est avancé par le solveur (`VehicleSimulator.cs:187`) ;
  - la gomme est déposée par le solveur (`VehicleSimulator.cs:344`) et publiée par la session (`PhysicsSession.cs:241`) ;
  - les deux sont créés par composition (`SessionComposer.cs:38-39`).
- **Aucun champ statique mutable** dans Physics. `ITireForceModel` (`BrushTireForceModel`) est sans état.
- **État mutable du solveur** : environ 43 champs dans les partiels de `VehicleSimulator`, plus une douzaine de composants (`DamageModel` ~30 champs, `PowertrainModel` ~20 avec `GearboxModel` et `WheelTorqueDistributor`, `AerodynamicsModel`, `DriverAidsModel`, `TireContaminationModel`, `TireEmissionModel`, `TireSpatialState`, `TireFlatSpotState`). La plupart des tableaux ont 4 éléments.
- **Sillage** : `AeroWake` existe (`VehicleSimulator.Contract.cs:58`), absent de `IVehicleSimulation`, appelé seulement par `AeroScenarios`.
- **Collision de caisse** : 1 à 12 `ChassisCollisionSphere` par voiture (`VehicleSpecs.cs:36`).
- **Déterminisme** : `MathF.Exp`, `Pow`, `Atan2` et `Vector3` vectorisés dans le pas ; une seule empreinte de référence ; aucun essai sans AVX2.

## Fiche de cadrage

- **Symptôme** : aucune autre voiture ne peut exister. Le solveur ne sait pas sauvegarder ni restaurer son état, ce qu'exigent la réconciliation et le retour arrière en réseau.
- **Réussi si** :
  - sauvegarde, 1 000 pas, restauration, 1 000 pas : état identique au bit ;
  - N adversaires IA simulés avec la voiture du joueur, et collisions entre voitures qui conservent la quantité de mouvement ;
  - empreinte de la voiture seule inchangée sans adversaire ;
  - essai en jeu : 5 adversaires IA à Imola, contacts au premier virage.
- **Priorité** : exactitude et déterminisme, puis coût CPU (mesuré par voiture), puis durée.
- **Hors périmètre** :
  - transport réseau et prédiction ;
  - correctif du déterminisme entre machines (mesuré ici seulement) ;
  - évitement par l'IA ;
  - sillage entre voitures ;
  - dégâts dus aux contacts entre voitures ;
  - menu de choix des adversaires (`--opponents N` seulement).

## Options

- **État de piste** :
  - Retenu : le drapeau `SimulationSetup.AdvancesTrackState`, vrai pour le joueur et faux pour les adversaires. Identique au bit en solo, sans déplacer le pas de l'eau.
  - Écarté : déplacer l'avance de l'eau dans la session. Il faudrait reproduire au bit le temps simulé du solveur.
- **Instantané** :
  - Retenu : interface facultative `ISimulationStateStore`, avec écriture et lecture manuelles par composant via `StateWriter` et `StateReader`. Les tests vérifient par comparaison profonde par réflexion, dans le headless seulement.
  - Écarté : sérialisation par réflexion en production (allocations, AOT).
- **Collisions** : impulsions sphère contre sphère, résolues par la session après le pas de toutes les voitures, et appliquées au pas suivant par `IExternalContactTarget`. L'ordre est fixe (indices croissants), donc déterministe.
- **Déterminisme entre machines** : le choix du réseau (pas verrouillé ou synchronisation d'état) en dépend. Il est mesuré au prompt 01 et décidé dans le plan réseau.

## Pré-mortem

- **Un champ oublié dans l'instantané.** Garde : la comparaison profonde de tous les champs, au prompt 02.
- **Coût CPU par voiture trop élevé pour une grille.** Le prompt 05 mesure des µs par pas et par voiture, qui vont dans « Acquis ».
- **Impulsions instables à 1 000 Hz** (rebonds, interpénétration). Seuils dans le contrat, essai en jeu.

## Décisions

- 2026-12-01 : plan créé. Il démarre après la fusion des plans 27 (version de `FrameView`, `SolverRevision`) et 28.
