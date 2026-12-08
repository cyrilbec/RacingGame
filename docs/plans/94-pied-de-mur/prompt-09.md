# Prompt 09 — Imola, Daytona et Road Atlanta

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-geometrie.md](contrat-geometrie.md), [contrat-objets.md](contrat-objets.md).

- Objectif et périmètre : `<id>_wallfoot.json` et `wallfoot.json` des trois circuits ; aucun changement de code.
- Fichiers de départ : les deux réglages existants dans `tools/content/trackside/dressing/` et `content/stages/<id>/materials_look.json` (familles `beton`, `pneus`) ; `inventory_glb.py`.
- Réglages : Imola `tone` 0,35, Road Atlanta 0,7, Daytona 0,15 ; mêmes critères de murs que les deux premiers (ni grillages ni lisses sur poteaux).
- Contrôle : couverture ≥ 80 % ; à Daytona, les murs du haut du dévers sont couverts. Ajouter à `.claude/skills/import-circuit/finition.md` l'étape `build_wall_foot.py` pour un nouveau circuit.
- Scénarios d'itération : `RG_ONLY="équivalence scène de piste"`.
- Critère de sortie : trois fichiers générés, chiffres dans le compte rendu ; couverture insuffisante = `Bloqué (échec : …)`.
