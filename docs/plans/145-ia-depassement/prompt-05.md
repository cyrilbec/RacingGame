# Prompt 05 — Finalisation

Modèle : Haiku, thinking low

- **Objectif.** Contrôles du chantier, documentation, archivage.
- **Fichiers de départ.** `docs/mesures/ia-depassement.md`, `src/RacingGame.Race.Server/README.md` (course des IA), l'index de ce plan.
- **Contrôles.** `-Palier unit,architecture` ; `-Palier reference -Only IaCourse` et `-Only VoitureLente` ; `python -I tools/check_plans.py`.
- **Essai en jeu à demander.** Porsche Cup à Sebring, 8 IA : rouler 15 s par tour moins vite qu'elles, puis s'arrêter au bord de la piste. Attendu : elles passent en quelques virages, sans contact.
- **Critère de sortie.** Contrôles passés, documentation à jour, plan archivé selon `docs/plans/README.md`.
