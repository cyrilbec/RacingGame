# Prompt 04 — Re-parentage des matériaux de la voiture à l'import

Modèle : Haiku, thinking medium.

Contrats à lire : [contrat-carrosserie.md](contrat-carrosserie.md) (« Re-parentage à l'import »).

- Objectif et périmètre : `import_content.py` re-parente les instances de la voiture selon les rôles de `vehicle.json`, en copiant textures et facteurs ; journal `RG_IMPORT voiture`. — essai en jeu
- Fichiers de départ : `tools/unreal/import_content.py` (`object_pipelines` l.28-45, import de la voiture, `main` l.~326), `content/vehicles/porsche_992_gt3_cup/vehicle.json` (l.7-15).
- Scénarios d'itération : `import-content.ps1`, `capture-track-render.ps1 -Tag p04 -Views car -State sec -Quality Haut`.
- Critère de sortie : `manquants` vide pour les huit rôles, ou chaque absence justifiée dans les Acquis ; contrôle à l'œil : vernis brillant, vitres transparentes, jantes métalliques sur `avant34` et `roue`.
