# Chantier « perf-graphique » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-12-08)

- Besoin : voir les performances graphiques de chaque client (Godot, Unreal) pendant le jeu, pour juger les réglages graphiques.
- Réussi si : un réglage du lanceur, masqué par défaut, affiche dans les deux clients le même overlay (temps d'image, FPS, pire image, CPU rendu, GPU, dessins, primitives, VRAM), sans coût quand il est masqué.
- Hors périmètre : raccourci en jeu (refusé par l'utilisateur), journal ou fichier de mesures, banc automatique, graphe temporel.

## Faits établis (2026-12-08)

- Réglages graphiques : `HostRenderSetting` (contrat, `HostRenderData.cs`), lus par les clients via `IHostRenderSettings.RenderSetting` (`rg_host_render_setting`, déjà exporté) ; catalogue `OptionCatalog.Render.cs` + `RenderSettingTable.cs` ; page Graphismes du lanceur = groupes `render`, `render-image`, `render-light`, `render-world`.
- `RenduReglagesScenarios.VerifyBothClients` exige pour toute valeur de `HostRenderSetting` un `case` Godot, un `case` Unreal et une constante dans `rg_frame_view.h` (généré par `RacingGame.HeaderGenerator`) ; `VerifyCatalog` exige descripteur `Choice`/`NextStart` et choix = `auto` + table. D'où le branchement des deux clients dès le prompt 01.
- Unreal ne lit pas tous les rangs : boucle 0..`PARTICLE_SOFT_FADE` puis liste explicite (`RacingHostSubsystem.cpp` ~633).
- Rang 42 libre (37 et 38 réservés, 41 = `GrassVariation`). Moteurs : Godot 4.7, Unreal 5.8.
- Pas de remote `origin` : la remote s'appelle `racinggame-github`.

## Options

- Retenue : nouvelle valeur `HostRenderSetting.PerfOverlay`, mesures dans chaque client. Aucun nouveau membre d'interface, garde-fous existants réutilisés.
- Écartée : bit de `HostRenderEffect` (effets actifs par défaut, sens « effet graphique » faux).
- Écartée : option booléenne dédiée avec nouveau membre `IHostRenderSettings` (export natif en plus, pour le même résultat).
- Écartée : mesures remontées à l'hôte (contrat et coût en plus, l'hôte n'a pas à les connaître).

## Pré-mortem

- Overlay qui coûte lui-même : rien créé si masqué, texte reconstruit toutes les 0,5 s.
- Valeurs incomparables entre moteurs : sources fixées par le contrat, `n/d` plutôt qu'une approximation.
- Symbole Unreal 5.8 absent (`GNumDrawCallsRHI`…) : `n/d` prévu, compilation au prompt 03.
- Valeur instantanée illisible : fenêtre de 0,5 s, avec la pire image.

## Décisions

- 2026-12-08 : masqué par défaut ; lanceur seulement, pas de raccourci en jeu (utilisateur).
- 2026-12-08 : première rédaction (Haiku) remplacée : option `render.perf_overlay` inexistante dans le modèle d'options, découverte laissée au prompt 01, validation finale réduite à tort à `-HeadlessOnly`.
