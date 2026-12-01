# Chantier « différentiel » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Origine

Point 4.9 de l'audit d'architecture du 2026-12-01. L'audit affirmait à tort qu'il n'existait « pas de modèle de différentiel ». Corrigé ci-dessous.

## Faits établis (2026-12-01)

- **Un différentiel piloté existe par essieu** (`VehicleSimulator.WheelDrive.cs:44-52`). C'est un embrayage limité en vitesse relative : `transfer = clamp(Δω·I/(2dt), ±limit)`, et la roue gauche reçoit `T/2 − transfer`. Cette forme est correcte.
- **La limite contient des facteurs empiriques :**
  - Essieu : `limit = preload + |T|·clamp(lock%·0,01·AxleSpeedDifferenceSensitivity)·0,3`.
  - Centre : `·0,25`, plus `0,4`, `0,03` et `0,2` dans `ComputeCenterLock` (l.54-75).
  - Pour la 992 GT3 R (44 %), le blocage réel vaut 0,44 × 0,65 × 0,3 ≈ 8,6 % du couple d'entrée.
- **`preload` est utilisé comme borne du transfert d'un côté**, c'est-à-dire ΔT/2, et non comme écart de couple entre roues.
- **`GearboxKind`** {Synchronized, Dog, Planetary} (`GearChangeSpecs.cs:3`) est testé à `GearboxModel.cs` l.58, 87, 92, 145-147, 152, 174 et à `PowertrainModel.Drivetrain.cs` l.131.
- **Le README de Physics** (« Organisation interne de VehicleSimulator », l.326-339) garde les différentiels dans le cœur de `VehicleSimulator`.
- **Les 3 voitures** (992 GT3 R, 992 Cup, AMG GT3) sont en propulsion, avec un différentiel arrière seul : 55/44/28, 98/52/35, 80/40/25 (précharge en N·m, blocage traction et frein en %).

## Fiche de cadrage

- **Symptôme** : le blocage du différentiel n'a pas d'unité physique, à cause de facteurs magiques. On ne peut pas renseigner une voiture à partir d'une fiche technique, et le comportement en sortie de virage lent n'est pas réglable de façon crédible.
- **Réussi si** :
  - avec le bloc `rampLsd`, le transfert maximal vaut `(précharge + L·|T|)/2`, avec `L = μ·n·r_f/(r_r·tan θ)` ;
  - sans le bloc, les empreintes sont identiques au bit ;
  - essai en jeu : 992 GT3 R à Imola, sortie de Rivazza et de la Variante Alta sur l'accélérateur. Motricité, et aucun sous-virage de traction excessif.
- **Priorité** : fidélité physique, puis ressenti.
- **Hors périmètre** : différentiel central et transmission intégrale (aucune voiture concernée) ; boîte à double embrayage ; différentiel électronique.

## Options

- **Retenue : autobloquant à rampes** (choix de l'utilisateur, 2026-12-01). Référence : différentiel Salisbury, Milliken & Milliken, *Race Car Vehicle Dynamics*, chap. 20. Le blocage s'exprime par la géométrie (angles de rampe traction et frein, faces de friction, μ, rayons).
- **Écartée : blocage en % direct**. Plus simple à renseigner, mais ne relie pas le blocage à la géométrie.
- **Écartée : restructuration seule**. Les facteurs magiques restaient.

## Décisions

- 2026-12-01 :
  - La fraction de blocage est calculée une fois au chargement, pas de `tan` dans le pas.
  - Plafond `L ≤ 1`.
  - La précharge du nouveau bloc est un écart de couple entre roues (ΔT), donc le double de l'ancienne borne.
- 2026-12-01 : migration des 3 voitures, avec une géométrie dont `L_traction` et `L_frein` valent les % actuels du manifeste. Le blocage réel est multiplié par environ 5. Risque de sous-virage, d'où l'essai en jeu au prompt 05.

## Pré-mortem

- **Trop de blocage → sous-virage de traction.** Le prompt 05 relève les scénarios de virage existants avant et après.
- **Régression bit à bit sans le bloc.** Garde : l'empreinte au prompt 03.
- **`GearboxBehavior` change l'ordre des opérations.** Garde : l'empreinte au prompt 04.
