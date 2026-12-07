# Prompt 07 — Godot : rendu d'un rejeu en images

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-rendu-rejeu.md](contrat-rendu-rejeu.md).

- Objectif : `--offline-step` dans `RacingGameRoot.cs` (~73-79) et script `tools/godot/render-replay.ps1`, sur le modèle de `tools/unreal/render-replay.ps1`.
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/RacingGameRoot.cs` (création de `SessionStart` ~73-79, `ReadLinkName` ~336) ; `tools/unreal/render-replay.ps1` (paramètres ~3-9, ffmpeg ~109-122) ; `docs/replay.md` (« Rejeu dans le client », ~138-144).
- Retirer la dérogation Godot `OfflineStep` de « couverture du contrat ».
- Scénarios d'itération : `RG_ONLY=frontière : couverture du contrat|Replay`.
- Critère de sortie : les scénarios passent ; un rendu court (2 s à 30 i/s d'un rejeu de `content` ou produit par le headless) donne 60 images `frame_%06d.png`. Si Godot n'est pas disponible : `AVERT` et commande d'essai donnée dans le compte rendu.
