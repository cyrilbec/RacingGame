# Prompt 04 — Retrait de l'ancien mode : pneu

Modèle : Sonnet, thinking high (égalité au bit)

Contrats à lire : [contrat-voie-unique.md](contrat-voie-unique.md).

- Objectif : plus aucune branche `_modelState` dans le calcul du pneu ; seul le chemin `physicsModel` reste, identique au bit.
- Fichiers de départ : `src/RacingGame.Physics/VehicleSimulator.TireForces.cs` (`ComputeTireForces`, `UpdateTreadTwist`), `src/RacingGame.Physics/VehicleSimulator.TireLayers.cs` (`SetTireAmbient`, `SetTireSubRatePhase`, `ResetTireLayers`, `StepTireSubRate`), `src/RacingGame.Physics/VehicleSimulator.TireMath.cs` (`CoolTireTemperature`). Le sous-agent ne cherche rien d'autre.
- Règle : « Retrait de l'ancien mode » du contrat. Supprimer ensuite tout champ, méthode ou calcul local qui n'a plus de lecteur (adhérence statique : `staticCoverage`, `staticBlend`, `parkedWeight` si plus lus ; brosse historique ; `UpdateTreadTwist` ; camber historique `camberThrust` et `camberGrip`). Un calcul encore lu par le chemin `physicsModel` reste à sa place et dans le même ordre, même s'il semble historique (pentes `cornering`, `longitudinalStiffness`, `stabilitySpeed`, relaxation `effectiveAngle`).
- Ne pas toucher aux autres partiels (prompt 05), ni à `fingerprints/*.json`, ni aux scénarios.
- Scénarios d'itération : `RG_ONLY="Empreinte du mode nouveau"` après chaque fichier. Dérive = `Bloqué (dérive d'empreinte : <voiture>, <fichier>)`. Contrôle d'allocation : `RG_ONLY="zéro allocation"`.
- Critère de sortie : `grep -c "_modelState is\|_modelState !=\|_modelState ==" ` vaut 0 dans les trois fichiers ; empreinte inchangée ; compte rendu avec les lignes retirées par fichier et les symboles supprimés.
