# Contrat — inventaire des exceptions (écrit au prompt 01)

Lu par les prompts 01 à 08. Le prompt 01 remplace chaque section ci-dessous par les lignes mesurées ; les attentes en tête de section viennent de la branche `c68-72/unreal-parite` du 6 décembre 2026 (21 entrées `TransitionReason`) et se vérifient, elles ne se supposent pas. Colonnes : `Chemin du champ | Table | Classe | Lu par (Godot, Unreal, hôte) | Lot`. Lot : 03, 04, 05, 06, 07, « hors plan » ou « permanent ».

## Entrées de tables

À mesurer : toutes les entrées de `ReadElsewhere`, `ZeroAllowed`, `Marginal` et des tables `PendingPlan*`. Attendu en classe T : `View.Mirrors.YawDegrees|PitchDegrees|Custom` (lot 03), `Keychain.PositionMeters|VelocityMps|TwistRad|Squash` (lot 04), `OpponentExtras.Spray|Front|Top|Wet|Dust` (lot 05), plus tout champ ajouté par les prompts 03 à 09 du plan 71 et tout champ lu par Unreal seul sans le mot « transitoire » (candidats connus : `Ground.SkidPointCount`, `Wheels.Hub`, `Tyres.Emissions.WaterSprayKg`, `Camera.ReplayShot`).
Lots 06 et 07 : au plus 8 champs chacun, regroupés par fichier Godot à modifier ; le reste, s'il y en a, en lot 07 ; un lot vide reste vide.

## Lectures de Godot hors vue

À mesurer : lectures de `host.Settings.Vehicle` et de `UserSettingsView` (membres `MirrorLeft*`, `MirrorRight*`, `MirrorCenter*`, `ViewMotionPercent`), de `HostSettings.*` pour une donnée que la vue publie, et lectures de `materials_look.json` par expression régulière (`ReadLookObject`, `new Regex`) : les premières sont classées T (lot 03), les secondes X.

## Jetons

Liste des jetons du scénario C : noms de membres lus hors vue, écrits à partir des lectures mesurées ci-dessus (pas de constante numérique, pas de nom commun à la vue).
