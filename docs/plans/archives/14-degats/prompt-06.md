# Prompt 06 — Géométrie de collision écrasée

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-specs.md](contrat-specs.md), [contrat-etat.md](contrat-etat.md).

- **Objectif** : en `Full`, une caisse écrasée est réellement plus courte. Les sphères de la zone reculent de `CrushMeters` vers le centre de masse, rayon inchangé.
- **Fichiers de départ** : `Physics/VehicleSimulator.Chassis.cs` (`AdvanceChassis` ~l.18, `FindChassisImpact` ~l.57), `Physics.Headless/ChassisContactScenarios.cs`.
- **Code**
  - Copie mutable préallouée des centres de sphères, réinitialisée au `Reset`, mise à jour en fin de pas depuis `DamageState`.
  - `AdvanceChassis` et `FindChassisImpact` lisent cette copie au lieu de `_specs.ChassisCollisionSpheres` en `Full`, avec le même chemin de code en `Off` (empreintes au bit près).
  - Direction du recul : normale extérieure de la zone (avant : −X, gauche : −Y…), pas le rayon vers le centre de masse.
  - Les sondes de sol ne bougent pas (`Floor` borné à 5 cm).
- **Risques à vérifier** : pas d'interpénétration créée par le recul lui-même (le recul s'éloigne de l'obstacle) ; balayage continu inchangé ; 0 octet par pas.
- **Scénarios** (« Dégâts »)
  - Deux chocs frontaux successifs à 30 km/h : le second contact a lieu plus tard d'un écart cohérent avec l'écrasement du premier.
  - `--chassis metrics` (essais « frontal », « angle à deux appuis », « glissière », « bord mince », « frottement soutenu ») sans régression.
  - « Empreinte dégâts » régénérée et justifiée.
- **Scénarios d'itération** : `RG_ONLY=Dégâts|Empreinte du solveur|sondes de caisse`.
- **Doc** : section « Géométrie » de `docs/degats.md` ; README de Physics, « Contacts de caisse » (sphères mobiles en `Full`) et « Où intervenir » : remplacer la mention de `VerifyEdgeGeometry`, qui n'existe pas, par les essais `--chassis`.
