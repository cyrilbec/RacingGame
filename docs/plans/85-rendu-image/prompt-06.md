# Prompt 06 — Godot : optique et atmosphère

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-godot.md](contrat-godot.md), [contrat-reglages.md](contrat-reglages.md).

- Objectif : côté Godot, `LensEffects`, `DepthOfField`, `VolumetricFogQuality`, `LightShafts`, selon le contrat Godot.
- Fichiers de départ (dans `src/clients/RacingGame.Client.Godot/`) : nouveaux `Look/LensEffects.cs`, `Look/lens_effects.gdshader`, `Look/DepthOfFieldView.cs`, `Look/FogQuality.cs` ; `Assembly/RenderSettingsApply.cs` (plan 82 : un `case` d'une ligne par réglage) ; `Assembly/RenderQualitySettings.cs` (`Apply`, ~58-76 : interrupteurs `VolumetricFog`) ; caméras : `Gameplay/ChaseCamera.cs` et la caméra de ralenti (rechercher `Replay` dans `Gameplay/`) pour le changement de caméra et la voiture suivie ; couche de l'interface (rechercher le `CanvasLayer` du HUD) ; `tools/godot/verify_render_look.gd` (le créer s'il n'existe pas encore : contrat Godot ; sinon ajouter les lignes).
- Le shader d'aberration ne s'applique pas à l'interface (couche inférieure à celle du HUD).
- Scénarios d'itération : `RG_ONLY=rendu :|frontière : client Godot` ; build du client Godot ; `verify_render_look.gd` en `--headless`.
- Critère de sortie : build et `verify_render_look.gd` verts (chaque choix relu) ; ces réglages absents des manques Godot du garde-fou.
