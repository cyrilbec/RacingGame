# Prompt 07 — Friction et thermique des freins

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-freins.md](contrat-freins.md).

- Objectif : implémenter le contrat freins : facteur `μ(T_d)/μ_nom` sur le couple de frein et sur le couple retiré par l’ABS, bilan thermique avec convection selon la vitesse et rayonnement, ambiante de la météo.
- Fichiers de départ : `src/RacingGame.Physics/VehicleSimulator.DriverAids.cs` (`RemovedBrakeTorque` ~31, `MaxBrakeTorque` ~33, `GetWheelBrakeTorque` ~47), `VehicleSimulator.cs` (`UpdateWheelRotation` ~467–474). Ambiante : le branchement fait par le prompt 04 du plan 109 pour la thermique des pneus (chercher sa lecture dans `VehicleSimulator.Tires.cs`) ; 20 °C sans météo.
- Bloc absent : constantes historiques au bit près ; 0 allocation par pas.
- Ne pas modifier les scénarios du Prompt 01 ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d’itération : `RG_ONLY=freins|abs|empreinte|carbone`.
- Critère de sortie : B1 à B4 verts, empreintes et scénarios ABS identiques.
