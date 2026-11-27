# Prompt 08 — RacingGameRoot et VehicleView : assemblage

Modèle : Sonnet, thinking medium

Rebaser d'abord sur le plan 04 s'il a été fusionné.

- `RacingGameRoot` : extraire le chargement du véhicule et la configuration du tableau de bord (méthodes privées autour de la ligne 400) et le pipeline audio (`LoadStudioBank`, `ResolveBank`) dans des classes d'assemblage du client ; `_Ready` et `_Process` ne gardent que l'ordre des étapes. Conserver la règle de `docs/ARCHITECTURE.md` : sortie du jeu sur toute exception de chargement, scène à moitié construite libérée.
- `VehicleView` : séparer par responsabilité visible (roues et déformation, tableau de bord, éléments mobiles du cockpit) sans changer le rendu.
- Vérifications Godot : `verify_dashboard_display.gd`, `verify_dashboard_leds.gd`, `verify_tire_deformation.gd`, `verify_wiper.gd`, `verify_stage_replay.gd`. Mettre à jour « Couplages à surveiller » de `docs/ARCHITECTURE.md`.
- Essais en jeu : chargement de la Porsche à Imola, vue intérieure (tableau de bord, essuie-glaces, rétroviseurs), son moteur FMOD.
