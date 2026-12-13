# Prompt 07 — Données : radial à source unique, clés sans effet

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-donnees.md](contrat-donnees.md).

- Prérequis : aucune autre branche ni worktree n'a de changement en cours sur `content/vehicles/*/vehicle.json` (`git worktree list`, puis `git -C <worktree> status --short content/vehicles` sur chacun) ; sinon `Bloqué (conflit de données : <branche>)`.
- Objectif : sections « Radial » et « Clés de composé sans effet » du contrat. Aucun bit de `solver-m1.json` ne change.
- Fichiers de départ : `src/RacingGame.Physics/VehicleSimulator.TangentForces.cs` (`StepTangent`), `src/RacingGame.Physics/Contracts/PhysicsModelRevision.cs` (`PhysicsModelAxleSpecs`), `src/RacingGame.Physics/Configuration/PhysicsModelParser.cs` (`AxleParameters`, `Axle`, `RejectKeys`), `src/RacingGame.Physics/Configuration/VehicleConfiguration.Validation.cs` (`ValidateCompounds`), `src/RacingGame.Physics/Configuration/VehicleComponentConfigurations.cs`, les quatre `content/vehicles/<voiture>/vehicle.json`, `content/vehicles/vehicle.schema.json`, `content/vehicles/porsche_992_gt3_cup/SPECIFICATIONS.md`, et les scénarios nommés dans le contrat.
- Ordre : (1) radial et retrait des trois clés de `physicsModel` dans les quatre manifestes et les variantes de `src/RacingGame.Physics.Headless/variants/` ; (2) épreuve de perturbation, une clé à la fois, verdict consigné ; (3) retrait et refus des clés mortes ; (4) Cup : ligne de `SPECIFICATIONS.md`.
- Contrôle à ajouter : « données du pneu : clés retirées refusées », un manifeste en mémoire avec `physicsModel.front.radialDampingNsPerM` donne l'erreur du contrat, et un par clé morte retirée.
- Ne pas modifier `fingerprints/solver-m1.json` ; ne pas lancer `--update-fingerprints`. Un seuil faux dans un scénario existant = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY="Empreinte du mode nouveau|données du pneu|texture FFB"` ; plus les fragments des scénarios modifiés.
- Critère de sortie : `git grep -n "radialDampingNsPerM\|unsprungMassKg\|radialStiffnessNPerM" -- content src` ne rend que le message de refus et son contrôle ; empreinte inchangée ; tableau « clé → morte ou vivante (contrôle qui bouge) » dans le compte rendu, à reporter en Acquis.
