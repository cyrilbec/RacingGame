# Prompt 11 — Revue du diff

Modèle : Sonnet, thinking high

- Objectif : lire `git diff <base du plan>...HEAD` (base : commit qui précède le prompt 01, `git log --oneline -- docs/plans/79-hote-calcule-client-applique`) ; corriger erreurs de signe, d'unité, de repère, d'ordre des publieurs, allocations par `Tick` ; signaler ce qui dépasse.
- Ne pas modifier les scénarios.
- Fin : banc des contrôles de cadence de `RacingGame.Host` (`exclusif machine`) ; un `AVERT` se signale.
- Scénarios d'itération : `./tools/rg-only-from-diff.ps1`.
- Critère de sortie : liste des corrections ; banc sans `FAIL`.
