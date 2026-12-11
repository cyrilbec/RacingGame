# Prompt 05 — Ajouter l’écoulement transversal

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-vol-vent.md](contrat-vol-vent.md).

- Objectif : ajouter l’effort d’écoulement transversal de la carrosserie pour le vol, le saut et les incidences jusqu’à ±180° en tangage, et ses trois champs de manifeste, schéma et validateur compris.
- Fichiers de départ : `Simulation/AerodynamicsModel.cs` (`Compute` ~175, carrosserie ~178–210), `Contracts/AeroSpecs.cs` (spécification de la carrosserie), `content/vehicles/vehicle.schema.json`, `tools/content/validate_vehicle_schema.py`.
- Surface nulle : aucun calcul, identique au bit près. Ne pas modifier les scénarios du Prompt 01 ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d’itération : `RG_ONLY=aérodynamique|empreinte`.
- Critère de sortie : cas de force, de vitesse limite et de symétrie verts ; scénarios aéro historiques identiques.
