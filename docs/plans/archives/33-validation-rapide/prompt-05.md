# Prompt 05 — Finalisation

Modèle : Haiku, thinking low

- Objectif et périmètre : validation, mesure finale, documentation, archivage. Pas de nouvelle fonctionnalité ; une correction délicate de `tools/verify.ps1` est confiée à un sous-agent `sonnet` demandé explicitement.
- Mesure : `./tools/verify-quick.ps1` complet deux fois (exception aux validations répétées) ; médiane de `total` comparée à la référence du prompt 01 (Acquis). Critère du plan : −40 %. Non atteint : le noter avec les parts mesurées, sans rien ajouter.
- Documentation : `docs/regles-agents.md` si une règle de validation y cite la durée ou l'ordre des tests Godot ; sinon aucune. Vérifier que `tools/README.md` décrit `durees.txt`, `-GodotJobs`, `rg-only-from-diff.ps1`.
- `docs/plans/33-validation-rapide/contexte.md` : section « Résultat » (référence, final, gain en %, parts).
- Archivage et fin de plan : `docs/plans/README.md`, « Checklist de fin de plan ».
- Critère de sortie : deux passes complètes réussies, gain relevé, plan archivé.
