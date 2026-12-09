# Prompt 03 — Poses et montage

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-plans.md](contrat-plans.md).

- Objectif : écrire `ReplayShotPoses` et `ReplayEditor`.
- Fichiers de départ : `src/RacingGame.Frontend/Camera/Replay/` (squelettes), `src/RacingGame.Physics.Headless/ReplayTvScenarios.cs` (attentes), `src/RacingGame.Host/Presentation/CameraDirector.cs` (`LookRotation` ~l.173, à recopier).
- Ne pas modifier `ReplayTvScenarios.cs` ni ses seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=replay tv`.
- Critère de sortie : les trois contrôles « replay tv » passent.
