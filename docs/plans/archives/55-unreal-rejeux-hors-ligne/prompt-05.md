# Prompt 05 — Script de rendu et vidéo

Modèle : Haiku, thinking medium.

Contrats à lire : [contrat-rejeu.md](contrat-rejeu.md) (« Script »).

- Objectif et périmètre : `tools/unreal/render-replay.ps1`, assemblage ffmpeg facultatif, estimation de durée affichée au départ.
- Fichiers de départ : `tools/unreal/capture-track-render.ps1` (modèle : requête de session, tâche, lancement, attente), `tools/unreal/find-unreal.ps1`.
- Scénarios d'itération : `render-replay.ps1 -Replay <rejeu du prompt 01> -Mode cinema -Resolution 1280x720 -Duration 5`.
- Critère de sortie : 300 images ; `video.mp4` si ffmpeg est présent, sinon message clair ; code de retour 0.
