# Prompt 06 — Collisions entre voitures

Modèle : Sonnet, thinking high (impulsions, signes, conservation)

Contrats à lire : [contrat-adversaires.md](contrat-adversaires.md).

- **Objectif et périmètre** : section « Collisions » du contrat. Écrire d'abord les trois scénarios avec leurs seuils, puis le code.
- **Fichiers de départ** :
  - `src/RacingGame.Physics/VehicleSimulator.Chassis.cs` l.36-263 : contacts caisse-barrière, restitution, frottement, masse et inertie, application d'impulsion ;
  - `src/RacingGame.Physics/Contracts/VehicleSpecs.cs` l.36 et l.204 (`ChassisCollisionSphere`) ;
  - `src/RacingGame.Session/PhysicsSession.cs` : `AdvanceCore` (adversaires du prompt 05).
- **Contraintes :**
  - Repère ISO 8855, unités SI. `n` va de b vers a, et l'impulsion appliquée à a vaut `+J·n`.
  - `e` et `μ` sont lus, pas recopiés.
  - Une fois écrits, les seuils du contrat ne changent plus ; un seuil faux = `Bloqué (échec : …)`.
- **Scénarios d'itération** : `RG_ONLY=collisions|adversaires|Empreinte du solveur` ; fin de prompt : headless complet.
- **Critère de sortie** : les trois scénarios de collision sont verts ; solo inchangé.
