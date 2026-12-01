# Prompt 03 — Recalage mouillé des trois voitures

Modèle : Sonnet, thinking medium (recalage par les bandes, contrôle des effets de bord).

Contrats à lire : [contrat-modele.md](contrat-modele.md), [contrat-calage.md](../archives/20-calibrage-physique/contrat-calage.md) (archivé après finalisation du plan 20 : si le chemin n'existe pas, lire `docs/plans/archives/20-calibrage-physique/contrat-calage.md`).

- Objectif et périmètre : relancer `--calibrate-real <véhicule> --group wet` pour les trois voitures avec le nouveau modèle ; viser W8, W9, W10 (et W11 pour la Cup) dans leurs bandes sans sortir du sec ni des autres W déjà tenus.
- Leviers autorisés : `evacuationMm` et `treadDepthMm` du pneu pluie, `FullLiftDepthMeters` (constante unique du modèle), `WetnessReferenceMeters`. Aucun autre.
- Fichiers de départ : `src/RacingGame.Physics/Simulation/Aquaplaning.cs`, `src/RacingGame.Client/vehicles/*/vehicle.json` (pneus pluie).
- Régénérer les empreintes JSON ou du solveur uniquement si une valeur de manifeste change (commit séparé par voiture).
- Scénarios d'itération : `RG_ONLY="calibrage réel|aquaplanage|pneus pluie"` ; fin de prompt : headless complet.
- Règle : une bande inatteignable sans sortir une autre : ne force pas ; consigne levier essayé, valeur atteinte, bande bloquante. Pas de seuil modifié.
- Critère de sortie : W8, W9, W10 dans leurs bandes pour les trois voitures (W11 Cup) ; sinon `Bloqué (échec : bande <Id>)` avec le tableau des valeurs.
