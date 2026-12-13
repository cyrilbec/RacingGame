# Prompt 05 — Retrait de l'ancien mode : châssis, direction, état

Modèle : Sonnet, thinking high (égalité au bit)

Contrats à lire : [contrat-voie-unique.md](contrat-voie-unique.md).

- Objectif : plus aucune branche `_modelState` dans `VehicleSimulator` ; `_modelState` est non nul par construction.
- Fichiers de départ : `src/RacingGame.Physics/VehicleSimulator.Suspension.cs` (`ComputeSuspensionForce`, `TransferWheelForces`, `StepRigidAxleWheel`), `src/RacingGame.Physics/VehicleSimulator.Kinematics.cs` (`TransferKinematicWheelForces`), `src/RacingGame.Physics/VehicleSimulator.SteeringCues.cs` (`BuildSteeringOutput`), `src/RacingGame.Physics/VehicleSimulator.MountCompliance.cs` (`BeginMountCompliance`, `MountSetbackOffset`), `src/RacingGame.Physics/VehicleSimulator.cs` (`Advance`, `ReleaseCarcass`), `src/RacingGame.Physics/VehicleSimulator.State.cs` (`PreparePhysicsModelState`, `SaveState`, `LoadState`).
- Règle : « Retrait de l'ancien mode » du contrat. Direction : seul `SteeringDynamics.ColumnTorque` reste ; le couple par moments de pivot disparaît s'il n'a plus de lecteur. Suspension rigide : seule l'intégration implicite reste.
- `PreparePhysicsModelState` : `SetVehicleSpecs` refuse déjà un `VehicleSpecs` sans modèle (prompt 06) ; le cas `model is null` disparaît, le paramètre devient `PhysicsModelSpecs model`.
- `SaveState` et `LoadState` : le format en mode `physicsModel` reste identique octet pour octet ; seul le chemin sans modèle disparaît.
- Ne pas modifier `fingerprints/*.json` ni les scénarios.
- Scénarios d'itération : `RG_ONLY="Empreinte du mode nouveau"` après chaque fichier ; puis `RG_ONLY="instantané :|zéro allocation"`. Dérive = `Bloqué (dérive d'empreinte : <voiture>, <fichier>)`.
- Critère de sortie : `git grep -n "_modelState is\|_modelState !=\|_modelState ==\|_modelState!" -- src/RacingGame.Physics` vide ; empreinte inchangée ; compte rendu : lignes et champs privés retirés.
