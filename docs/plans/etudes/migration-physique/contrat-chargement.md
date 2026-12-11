# C1 — Chargement, versions, rejeu et caches

Décision : [decision.md](decision.md). Lu par 108-01, 108-02, 108-07, 109-01, 109-08.

## Sélection du mode

- Le mode se choisit **à la composition**, par voiture, et ne change pas pendant une session. Source unique : le bloc optionnel `physicsModel` du `vehicle.json` (clé de premier niveau).
- Bloc absent : mode historique, mêmes opérations flottantes, mêmes bits. Aucune lecture, aucun calcul du mode nouveau n'est exécuté.
- Retour arrière : retirer le bloc (ou le renommer) ; effet à la composition suivante.
- `schemaVersion` reste 1 : le schéma est additif et une version du jeu qui ignore le bloc le rejette déjà (clés inconnues refusées).

| Champ du bloc | Type, unité | Plage | Défaut |
| --- | --- | --- | --- |
| `revision` | entier | `PhysicsModelRevision.Current` (1) | obligatoire |
| `front`, `rear` | objets de paramètres d'axe | table de C6 | obligatoires |
| `suspension` | objet : producteur de tables, trains liés | table de C6 | historique si absent |

`PhysicsModelRevision.Current` (nouveau, `RacingGame.Physics.Contracts`) vaut 1 ; il s'incrémente quand une empreinte de `fingerprints/solver-m1.json` change volontairement. `SolverRevision.Current` (10) ne bouge que si une empreinte de `fingerprints/solver.json` change : interdit pour un ajout du mode nouveau.

## Erreurs de chargement (message explicite, chemin JSON, aucune conversion silencieuse)

- `revision` inconnue (supérieure à `Current` ou nulle) : refus nommant la révision lue et la révision connue.
- Bloc incomplet : refus nommant le premier paramètre manquant.
- Paramètre hors plage ou d'unité douteuse (hors bornes de C6) : refus.
- Paramètre **dérivé** saisi dans un manifeste du mode nouveau : refus. Liste : `peakSlipAngleDegrees`, `peakSlipAngleLoadExponent`, `longitudinalRelaxationLengthMeters`, `lateralRelaxationLengthMeters`, `staticGripMultiplier`, `longitudinalSlipStiffness`, `carcassLateralDampingRatio`, `roadTorqueRetention`. Avec le bloc, `tireCompound.peakSlipAngleDegrees` cesse d'être obligatoire.
- Paramètre du mode nouveau sans essai d'identification dans C6 : refus (liste fermée au schéma, `additionalProperties: false`).
- `physicsModel` valide mais tables de cinématique absentes alors que `suspension` les exige : refus.

Le schéma (`content/vehicles/vehicle.schema.json`), le chargeur (`VehicleConfigLoader.LoadPackage`) et `tools/content/validate_vehicle_schema.py` portent les mêmes règles.

## Identités, rejeu et caches

`PhysicsModelSignature` (nouvelle chaîne) : `legacy` si le joueur et tous les adversaires sont historiques ; sinon `m<revision>|opp=<Hz>|<idVoiture>:<revision>,…` en ordre de grille (joueur d'abord), `opp` valant 550.

| Support | Ajout | Lecture d'un ancien fichier | Rejet |
| --- | --- | --- | --- |
| `ReplayHeader` | `PhysicsModelSignature`, `FormatVersion` + 1 | absent = `legacy` | **Refus** (pas un avertissement) si la signature diffère de celle de la session ; message nommant les deux |
| `OptimalTrajectory` et caches IA | `ModelSignature` (lié à `SolverRevision` existant) | absent = `legacy` | Fichier ignoré avec `AVERT` si différent ; régénération par `--ai-optimal-refine` pour la voiture basculée seulement |
| `fingerprints/solver-m1.json` (nouveau) | schéma 2 calqué sur `solver.json`, clé `physicsModelRevision` | — | `révision du modèle` échoue si l'empreinte change sans incrément de `PhysicsModelRevision.Current` |

`ReplayCompatibility.Check` garde ses règles (véhicule, circuit, Hz, `SolverVersion` en refus ; empreintes SHA en avertissement) et ajoute le refus sur la signature. L'empreinte SHA-256 de configuration inclut le bloc : changer un paramètre donne un avertissement, changer de mode donne un refus.

## Grille mixte et Reset

- Chaque voiture (joueur et adversaires) porte son mode ; l'ordre d'exécution, la planification à 550 Hz et les journaux d'eau suivent [C2](contrat-etat-cadence.md).
- `Reset` et `LoadState` restaurent l'état du mode de chaque voiture ; un état de mode nouveau ne se charge jamais dans une voiture historique (refus).

## Cas numériques et preuves

| Id | Entrées | Résultat attendu | Tolérance |
| --- | --- | --- | --- |
| H1 | Les 4 manifestes sans bloc, 400 et 1 000 Hz, 10 manœuvres | 80 empreintes de `solver.json` identiques (4 × 2 × 10) ; `SolverRevision` = 10 | égalité au bit |
| H2 | Rejeu enregistré avant le bloc (`FormatVersion` ancien), grille historique | verdict `Exact` | exact |
| H3 | Rejeu `m1|opp=550|…` lu par une grille historique, et inverse | `Refus`, message avec les deux signatures | exact |
| H4 | `revision` 99 ; bloc sans `front` ; `peakSlipAngleDegrees` présent | trois erreurs de chargement distinctes, chemin JSON nommé | message contient le chemin |
| H5 | Grille de 8 : joueur nouveau, adversaires 0,2,4,6 nouveaux et 1,3,5,7 historiques, série puis 2 travailleurs | série = parallèle au bit ; voitures historiques identiques à une grille toute historique | égalité au bit |
| H6 | `OptimalTrajectory` sans `ModelSignature`, voiture nouveau mode | ignoré, `AVERT` | exact |
| H7 | Retour arrière : retirer le bloc puis recomposer | empreinte = H1 | égalité au bit |

Rejeu des essais : `RG_ONLY="physique : H"`.
