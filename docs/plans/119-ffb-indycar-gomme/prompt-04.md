# Prompt 04 — Masse de bande dans le solveur

Modèle : Sonnet, thinking high (égalité au bit et pas exact du second ordre)

Contrats à lire : [contrat-masse-bande.md](contrat-masse-bande.md).

- Objectif et périmètre : implémenter l'algorithme du contrat dans la surcharge de `TangentDynamics.Step` créée au prompt 03, puis le câblage (`PhysicsModelAxleSpecs.BeltMassKg`, `PhysicsModelState.CarcassVelocityMetersPerSecond`, `VehicleSimulator.StepTangent`). Pas de clé de manifeste ici (prompt 05) : `BeltMassKg` vaut 0 pour toutes les voitures.
- Fichiers de départ : `src/RacingGame.Physics/Simulation/TangentDynamics.cs` (`Step`), `src/RacingGame.Physics/Simulation/PhysicsModelState.cs` (`CarcassDeflectionMeters`, remise à zéro, écriture, lecture), `src/RacingGame.Physics/Contracts/PhysicsModelRevision.cs` (`PhysicsModelAxleSpecs`), `src/RacingGame.Physics/VehicleSimulator.TangentForces.cs` (`StepTangent`). Le sous-agent ne cherche rien d'autre.
- Aucune allocation dans le pas ; les branches `exp`, `sin`, `cos` ne s'exécutent que si `MassKg > 0`.
- Ne pas modifier `src/RacingGame.Physics.Headless/BeltMassScenarios.cs` ni ses seuils ; un seuil faux = `Bloqué (échec : …)`. Seule valeur attendue réajustable : un scénario qui fige la taille de l'état en octets (le nommer dans le compte rendu).
- Scénarios d'itération : `RG_ONLY="masse de bande|Empreinte|physique : "` ; fin de prompt : headless complet.
- Critère de sortie : B1 à B6 réussis, empreintes du solveur inchangées sans `--update-fingerprints`, suite complète verte.
- Acquis à proposer : symboles ajoutés, coût mesuré par `Step` si disponible, ajustement éventuel de taille d'état.
