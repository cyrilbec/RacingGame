# Prompt 05 — Finalisation

Modèle : Haiku, thinking low (mécanique : documentation, validation, archivage).

- Objectif et périmètre : finaliser le chantier. Pas de nouvelle fonctionnalité.
- Fichiers de départ : `docs/plans/41-gouttes-carrosserie/index.md` (liste des prompts et Acquis), `src/RacingGame.Client/Vehicle/README.md` si présent (mention du film d'eau).
- Scénarios d'itération : aucun.
- Étapes : `./tools/verify-quick.ps1` complet depuis la racine ; corriger uniquement les erreurs de ce chantier. Les erreurs préexistantes (README Unreal `src/RacingGame.Unreal/README.md`, `import-report.json`, index du plan 37) sont signalées, pas corrigées. Puis `git mv docs/plans/41-gouttes-carrosserie docs/plans/archives/`, liens corrigés, commit `docs(plan 41): finalisation`.
- Critère de sortie : `python -I tools/check_plans.py` sans erreur pour le plan 41 ; compte rendu avec le résultat de `verify-quick` (échecs compris) et la liste des essais en jeu restants.
