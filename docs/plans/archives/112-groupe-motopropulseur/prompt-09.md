# Prompt 09 — Bancs virtuels moteur, transmission et frein

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-calibrage-gmp.md](contrat-calibrage-gmp.md).

- Objectif : ajouter les essais G1 à G6, H, B1 à B3 et D1 de la table du contrat comme bancs déterministes. Chacun isole son sous-système (moteur seul, transmission à couple imposé, roue freinée seule, direction à l’arrêt) et imprime la grandeur identifiée face à sa cible, sans assertion de voiture complète.
- Fichiers de départ : `src/RacingGame.Physics.Headless/CalibrationBench.Setup.cs`, `CalibrationScenarios.cs`, `CalibrationTargets.cs`, `CalibrationTargetScenarios.cs`, et les bancs pneu seul et train seul du prompt 09 du plan 108, à prendre pour modèle.
- Commande documentée dans le README du headless : un banc par véhicule, sortie résumée.
- Scénarios d’itération : `RG_ONLY=calibrage`.
- Critère de sortie : bancs exécutables sur les quatre voitures, sorties listées.
