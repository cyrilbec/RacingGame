# Chantier « perf-graphique » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Faits établis (2026-12-08)

- Les options sont dans un catalogue de l'hôte (`src/RacingGame.Host/Options/OptionCatalog.cs`), groupés ; le lanceur affiche les groupes `render`, `render-image`, `render-light`, `render-world` (`src/RacingGame.Launcher/MainWindow.axaml.cs`).
- Godot a déjà un HUD de télémétrie (`FfbTelemetryHud`) ; Unreal a `RacingHud.cpp`.
- Pas de remote `origin` dans ce dépôt : la remote s'appelle `racinggame-github`. Base du worktree : `main` local, à jour.
- Plus grand numéro de plan sur les branches locales : 92 (plan 93 attribué).

## Décisions

- 2026-12-08 : mesure faite côté client (pas de nouveau membre de contrat hôte) ; seule l'option traverse la frontière.
- 2026-12-08 : désactivé par défaut ; interrupteur dans le lanceur seulement, pas de raccourci en jeu (demande de l'utilisateur).
- 2026-12-08 : options écartées : mesures de rendu remontées par l'hôte (ajoute du contrat et du coût pour rien).
- Le plan n'ajoute aucun test Godot par les agents ; rendu validé à l'œil par l'utilisateur.
