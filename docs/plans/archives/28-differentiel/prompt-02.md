# Prompt 02 — Bloc de manifeste et specs

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-rampes.md](contrat-rampes.md).

- **Objectif et périmètre** : sections « Manifeste » et « Specs » du contrat : schéma, configuration, chargement, validation, `RampLimitedSlipSpecs.Create`. Le pas n'est pas touché (prompt 03).
- **Fichiers de départ** :
  - `src/RacingGame.Client/vehicles/vehicle.schema.json` : `$defs.differential` ~l.4304-4353 ;
  - `tools/validate_vehicle_schema.py` ;
  - `src/RacingGame.Physics/Configuration/VehicleComponentConfigurations.cs` : `DifferentialSetConfiguration` et `DifferentialConfiguration`, `ToSpec` ~l.111-125 ;
  - `src/RacingGame.Physics/Configuration/VehicleConfigLoader.cs` : différentiels l.113, 119, 262, 281-285 ; messages avec chemin JSON (modèle ~l.345-351) ;
  - `src/RacingGame.Physics/Configuration/PhysicsJsonContext.cs` l.16-34 (enregistrer le nouveau type) ;
  - `src/RacingGame.Physics/Contracts/VehicleComponentSpecs.cs` l.88-94.
- **Contraintes :**
  - Une borne s'écrit une seule fois : constante `RampLimitedSlipSpecs.Min*` et `Max*`, reprise par le chargeur.
  - Ne pas modifier les scénarios du prompt 01 ; un seuil faux = `Bloqué (échec : …)`.
- **Scénarios d'itération** : `RG_ONLY=autobloquant à rampes : formule|autobloquant à rampes : manifeste|VehicleContract|Empreinte du solveur` ; fin de prompt : headless complet (seul le virage lent peut encore échouer).
- **Critère de sortie** : formule et manifeste verts ; empreintes inchangées.
