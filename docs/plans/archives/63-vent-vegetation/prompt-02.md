# Prompt 02 — Vent dans la physique, la session et le replay

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-vent.md](contrat-vent.md).

- Objectif : sections « Physique et session ». Rien dans l'hôte.
- Fichiers de départ : `Physics/Contracts/AeroSpecs.cs`, `Physics/Simulation/AerodynamicsModel.cs` (`SetAtmosphere` ~l.68, `Compute` ~l.170), `Physics/VehicleSimulator.Contract.cs` (~l.20), `Session/PhysicsSession.cs` (comme `ConfigureTrackWater`), `Session/Hosting/SessionComposer.cs`, `ReplayConditions.cs` (`ReplayConditionsCodec`).
- Scénarios à ajouter (`vent : physique`, dans `WindScenarios.cs`) : sans `Wind`, empreinte identique à la composition actuelle ; à vitesse égale, traînée plus forte vent de face que calme, plus faible vent arrière ; vent de travers Storm : écart latéral du signe du vent en ligne droite volant fixe ; `ActsOnCar` faux = calme au bit ; adversaire soumis au même vent ; enregistrement puis rejeu au bit avec vent ; replay sans clés → `Wind` null ; 0 allocation par pas.
- Avant d'écrire les attentes de signe, vérifier le repère sur `AeroScenarios.cs` (~l.31).
- Scénarios d'itération : `RG_ONLY=vent :|aéro|Replay :|empreinte|architecture`.
- Critère de sortie : verts ; aucune empreinte existante modifiée.
