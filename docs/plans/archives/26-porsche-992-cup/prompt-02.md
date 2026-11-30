# Prompt 02 — Rayon de roue par essieu : physique

Modèle : Sonnet, thinking high (beaucoup de sites dans le solveur, empreintes au bit près)

Contrats à lire : [contrat-rayon.md](contrat-rayon.md).

- Objectif : la physique accepte un rayon avant distinct (`physics.frontWheelRadiusMeters`), identique au bit en son absence.
- Ordre : 1) scénarios « rayon par essieu » (les trois cas du contrat) dans un nouveau fichier `src/RacingGame.Physics.Headless/WheelRadiusScenarios.cs`, enregistrés dans `Program.cs` près des autres `Run(...)` ; ils doivent échouer ; 2) schéma (`vehicle.schema.json`) et `VehicleConfigLoader` ; 3) `VehicleSpecs.FrontWheelRadiusMeters` et `WheelRadius(bool front)` ; 4) sites par roue du contrat.
- Fichiers de départ : ceux du contrat, sections « Manifeste » et « Physique », avec leurs lignes. Ne pas toucher aux sites « essieu moteur » ni au Host ni au client (prompt 03).
- Ne pas modifier les seuils des cas de référence. Un cas faux selon toi = `Bloqué (échec : …)` avec la mesure.
- Pas d'allocation dans le pas ; le choix d'essieu se fait par index de roue (avant = 0 et 1 si c'est la convention du solveur : vérifier dans `VehicleSimulator.cs` et l'écrire dans « Acquis »).
- Scénarios d'itération : `RG_ONLY="rayon par essieu|Empreinte du solveur|contrat"` ; fin de prompt : headless complet.
- Critère de sortie : les trois cas passent ; empreintes de la GT3 R et de l'AMG inchangées sans `--update-fingerprints` ; `README.md` du headless complété d'une ligne pour le nouveau scénario.
