# Prompt 03 — Autobloquant dans le pas

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-rampes.md](contrat-rampes.md).

- **Objectif et périmètre** : section « Pas » du contrat : `RampLimitedSlip` et la branche de `GetLeftWheelTorque`.
- **Fichiers de départ** :
  - `src/RacingGame.Physics/VehicleSimulator.WheelDrive.cs` : `GetLeftWheelTorque` l.44-52, `LimitDifferentialTransfer` l.78-79 ;
  - `src/RacingGame.Physics/README.md` : « Organisation interne de VehicleSimulator » l.326-339.
- **Contraintes :**
  - Sans bloc, l'expression l.47-49 reste identique caractère pour caractère. Empreintes inchangées.
  - 0 allocation, ni interface ni méthode virtuelle dans le pas.
  - Ne pas modifier les scénarios du prompt 01 ; un seuil faux = `Bloqué (échec : …)`.
- **Scénarios d'itération** : `RG_ONLY=autobloquant à rampes|Empreinte du solveur` ; fin de prompt : headless complet.
- **Critère de sortie** : les trois scénarios sont verts ; empreintes et plafonds d'allocation inchangés.
