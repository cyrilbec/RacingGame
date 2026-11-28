# Prompt 04 — Documentation, validation complète et archivage

Modèle : Haiku, thinking low

- Finalisation uniquement : pas de nouvelle fonctionnalité.
- Documentation : `docs/ARCHITECTURE.md` (section « Threads », mesure par composant), `docs/force-feedback.md` (renvoi vers le HUD), `src/RacingGame.Session/README.md` (`FrequencyMonitor`), `src/RacingGame.Physics.Headless/README.md` (scénarios « Fréquences »).
- `python -I tools/check_plans.py`, puis `./tools/verify-quick.ps1` complet depuis la racine du worktree ; une correction délicate est confiée à un sous-agent `sonnet` (escalade du skill `launch-plan`).
- Archivage : `git mv` du plan vers `docs/plans/archives/`, puis commit.
- Demander à l'utilisateur de tester en jeu : touche du HUD, valeurs à 400 et 2 000 Hz, FFB 360 / 500 / 1 000 Hz une fois le plan 10 mergé.
