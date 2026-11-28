# Prompt 07 — ControlsHost : réglages de cockpit et commande testable

Modèle : Sonnet, thinking medium

Résultat attendu : `ControlsHost` sous 500 lignes, comportement en jeu inchangé.

- Extraire les réglages de cockpit et de caméra (`AdjustCockpit`, `AdjustSeat`, `AdjustFov`, `SetInteriorFov`, `ResetFov`, `SetViewMotion`, rétroviseurs, `CommitCameraChange`, `MarkCameraDirty`, `FlushCamera`) dans une classe du client dédiée.
- Déplacer la logique pure de construction de la commande (`PublishDriving`, `GatePedals`, grilles et rapports maintenus : `HeldGears`, `IsHeldGate`, `HeldGateActions`, `BlockHeld`, `MatchesGate`) vers `RacingGame.Controls` si elle ne dépend pas de Godot, avec des scénarios headless dans `ControlsScenarios` qui couvrent le comportement actuel (verrous de grille, pédales bloquées à la prise de focus, rapports maintenus).
- Vérifications Godot : `tools/verify_controls_ui.gd`, `verify_controls_simulator.gd`, `verify_free_camera.gd`, `verify_center_mirror.gd`. Mettre à jour `src/RacingGame.Client/controls.md` et `src/RacingGame.Controls/README.md`.
- Essais en jeu : volant et pédalier, boîte en H, réglages du siège et des rétroviseurs.
