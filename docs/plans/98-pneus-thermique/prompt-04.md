# Prompt 04 — Calibrage des trois véhicules — essai en jeu

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-thermique.md](contrat-thermique.md).

- Objectif : ajouter le bloc `thermal` aux `frontModel` et `rearModel` des trois véhicules (`content/vehicles/{2024_porsche_992_gt3_r,mercedes_amg_gt3,porsche_992_gt3_cup}/vehicle.json`, près de `heatCapacityJPerC`) et le calibrer pour que « thermique pneu : chauffe sur Imola » passe.
- Valeurs de départ (physiques : couche de 1-2 mm, ~0,05 kg d'air, pression à chaud ≈ 1,95 bar vers 80 °C) : `surfaceHeatCapacityJPerC` 1500, `gasHeatCapacityJPerC` 40, `hysteresisLossFraction` 0,2, `surfaceToBulkWPerC` 400, `bulkToGasWPerC` 25, `gasToAirWPerC` 5, `surfaceAirWPerC` 15, `surfaceAirWPerCPerMps` 2, `bulkAirWPerC` 5, `bulkAirWPerCPerMps` 0,5, `roadWPerC` 60, `coldPressureBar` 1,45.
- Calibrage : ajuster d'abord `hysteresisLossFraction`, `surfaceAirWPerCPerMps`, `roadWPerC`, `surfaceToBulkWPerC` ; garder `gasHeatCapacityJPerC` et `coldPressureBar` sauf pour tenir la pression ; rester dans les bornes du contrat et dans un facteur 2 des valeurs de départ, sinon `Bloqué (échec : …)` avec les températures par tour. Mêmes valeurs pour les trois véhicules si elles suffisent (mêmes pneus et masses proches).
- Contrôle de vraisemblance à la fin du tour 4 (affiché, à reporter) : surface 75-95 °C visée, masse 65-90, air intérieur 55-85.
- Ne pas modifier `TireThermalModelScenarios.cs`, `TireWarmupScenarios.cs`, `TireThermalScenarios.cs` ni leurs seuils.
- Recalages autorisés, et eux seuls : `fingerprints/solver.json` (procédure en tête de `SolverFingerprintScenarios.cs` ou dans `src/RacingGame.Physics.Headless/README.md`) et les trois clés « vehicle:* » de `JsonContextScenarios.Expected` (empreinte observée affichée par le scénario), avec une ligne de commentaire « plan 98, bloc thermal ».
- Scénarios d'itération : `RG_ONLY=thermique pneu|échauffement de la bande|empreinte|json`. Fin de prompt : headless complet. Échecs liés au nouveau grip : ceux de la MLTP et du tour optimal sont attendus jusqu'au prompt 06 (les lister) ; tout autre = `Bloqué` avec la liste.
- Acquis à proposer : valeurs retenues, températures et pression à la fin des tours 1, 3 et 4.
- Critère de sortie : « chauffe sur Imola » vert ; essai en jeu à proposer en fin de plan : 992 GT3 R, Imola, 4 tours depuis froid, grip réduit au tour 1.
