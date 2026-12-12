# Prompt 06 — Validateur générique et schémas des fichiers uniques

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-contenu.md](contrat-contenu.md).

- Objectif et périmètre : `tools/content/validate_content.py` (table `TYPES`, validation, `--self-test`) ; schémas de tous les types hors `content/stages/` : `vehicle` et `surfaces` (existants, `version` ajoutée), `vegetation/species`, `vegetation/phenology`, `wildlife/species`, `rig`, `trackside/assets`, `grading`, `impacts`, `acoustics-tuning`. Les types de spéciale sont déclarés dans `TYPES` sans schéma et signalés « schéma à venir » (pas d'échec) jusqu'au prompt 08.
- Fichiers de départ : `tools/content/validate_vehicle_schema.py` (modèle `Draft202012Validator`), `content/vehicles/vehicle.schema.json`, `content/surfaces/surfaces.schema.json`, sortie de `tools/content/inventory_content.py --json`.
- Rédaction d'un schéma : partir des clés de tous les fichiers du type, appliquer les règles du contrat (`additionalProperties: false`, `required`, `version` en `const`) ; ne jamais relâcher une règle pour qu'un fichier passe sans le noter dans le compte rendu.
- Scénarios d'itération : `python -I tools/content/validate_content.py` et `--self-test` ; `python -I tools/content/validate_vehicle_schema.py` toujours vert.
- Critère de sortie : les deux commandes réussissent ; Acquis : nombre de schémas, relâchements faits (type, chemin, raison) ou « aucun ».
