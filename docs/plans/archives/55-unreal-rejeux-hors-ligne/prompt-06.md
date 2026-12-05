# Prompt 06 — Finalisation

Modèle : Haiku, thinking low.

- Objectif et périmètre : finalisation seulement. Documentation : `src/clients/RacingGame.Client.Unreal/README.md` (rendu de rejeu, modes, ffmpeg), `docs/replay.md` (rendu hors ligne), `docs/portage-moteur.md` (API version 5 si faite). Validations et corrections éventuelles.
- Fichiers de départ : documents ci-dessus, `docs/plans/README.md` (clôture).
- Scénarios d'itération : suite headless complète, `./tools/verify-quick.ps1 -Client all`, `render-replay.ps1 -Mode pathtracer -Resolution 3840x2160 -Duration 3`.
- Critère de sortie : suite et verify-quick verts (échecs préexistants signalés) ; vidéo de 3 s en 4K ; essai listé (rejeu d'un tour complet) ; plan archivé.
