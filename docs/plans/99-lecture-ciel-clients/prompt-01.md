# Prompt 01 — Lire ou retirer les deux champs

Modèle : Sonnet, thinking low (layout natif `rg_frame_view.h` et miroir Unreal à garder cohérents).

- Objectif : soit Godot et Unreal lisent `Sky.LocalDayNumber` et `Sky.TimeAdvancing` (affichage de la date, indicateur de temps qui avance), soit les champs sortent de `FrameView.Sky` (version, `rg_frame_view.h`, miroirs) et restent internes à l'hôte. Retirer ensuite les entrées « plan 99 » de `ClientRegistry.NotRead`.
- Fichiers de départ : `src/RacingGame.Host.Contract/FrameView.Sky.cs`, `src/RacingGame.Host/SkyPublisher.cs`, `src/RacingGame.Physics.Headless/ClientRegistry.cs`.
- Scénarios d'itération : `RG_ONLY=frontière|contrat d'hôte|vue du ciel` ; fin de prompt : headless complet.
- Critère de sortie : `NotRead` sans entrée du plan 99, suite verte.
