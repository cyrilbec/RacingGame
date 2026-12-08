# Prompt 12 — Finalisation

Modèle : Haiku, thinking low

- Objectif : documentation, validation complète, archivage. Aucune nouvelle fonctionnalité.
- Docs : `src/RacingGame.AI/README.md` (section « Chrono optimal » : mode trajectoire, mesures, « Limites actuelles » à jour), `tools/ai/optimal_lap/README.md` (installation, commandes, budget), `src/RacingGame.Physics.Headless/README.md` (nouvelles commandes et scénarios), `docs/calibration-references.md` (P1 : chrono de l'IA à côté du QSS).
- Validation : suite headless complète, `pytest tools/ai/optimal_lap`, puis `./tools/verify-quick.ps1` complet depuis la racine.
- Archivage et liste d'essais selon `docs/plans/README.md`. Essai : `--ai-lap --ai-mode optimal --record` sur GT3 R / Imola, rejeu regardé dans Godot (ligne, freinages, glisse). Rappeler que le plan 96 (prompt 03) relit les `.optimal.json`.
- Critère de sortie : tout vert, plan archivé.
