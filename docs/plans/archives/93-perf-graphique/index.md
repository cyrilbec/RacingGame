# Chantier « perf-graphique » — index

Orchestrateur : Haiku, thinking low

Objectif : un réglage « Performances graphiques » de la page Graphismes du lanceur (masqué par défaut) affiche dans Godot et dans Unreal un même overlay : temps d'image, FPS, CPU rendu, GPU, dessins, primitives, VRAM.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 93-perf-graphique

## Règles communes

- Le réglage passe par `HostRenderSetting` et `IHostRenderSettings.RenderSetting` : aucun nouveau membre d'interface du contrat, aucune lecture hors `RacingGame.Host.Contract`.
- Les mesures sont faites par chaque client avec les API de son moteur ; rien ne remonte à l'hôte.
- Pas de raccourci en jeu ; le réglage s'applique au démarrage suivant (`NextStart`), comme les autres `render.set.*`.
- Ne pas modifier `RenduReglagesScenarios.VerifyCatalog` ni `VerifyBothClients` : ils couvrent le nouveau réglage d'office ; un échec se corrige dans le code.
- Validation : règle de `AGENTS.md`. Pas de lancement de Godot ni d'Unreal avant le prompt 04 ; le rendu est validé à l'œil par l'utilisateur, sans capture.

## Contrats figés

- [contrat-reglage.md](contrat-reglage.md) : valeur `HostRenderSetting.PerfOverlay = 45 (42 pris par HeadlightShadows sur main)`, option `render.set.perf_overlay`, lecture côté client. Prompts 01, 02, 03.
- [contrat-overlay.md](contrat-overlay.md) : lignes, formats, calculs et sources de mesure par moteur. Prompts 02, 03.

## Acquis

- Prompt 01 : réglage Performances graphiques de bout en bout (HostRenderSetting.PerfOverlay = 45 (42 pris par HeadlightShadows sur main), render.set.perf_overlay, en-tête C régénéré, lecture côté Godot (PerfOverlay) et Unreal (PERF_OVERLAY)), masqué par défaut ; scénario VerifyPerfOverlay ajouté.
- Prompt 02 : overlay Godot PerfOverlay (CanvasLayer, Layer 12, fenêtre 0,5 s, texte Consolas/monospace, créé seulement si render.set.perf_overlay = 1) ; build et scénarios frontière et réglages verts.
- Prompt 03 : overlay Unreal RacingPerfOverlay (Tick/Draw), branché dans ARacingHud::DrawHUD derrière RG_HOST_RENDER_SETTING_PERF_OVERLAY ; mêmes lignes que Godot, VRAM n/d ; scénarios frontière et réglages verts. Compilation Unreal non verte : erreur C2039 dans RacingEnvironment.cpp (fichier non modifié par le plan).

## Prompts

- [Prompt 01 — Réglage hôte, lanceur et branchement des deux clients](prompt-01.md) — Fait
- [Prompt 02 — Overlay Godot](prompt-02.md) — Fait — dépend de 01 — vague 2, parallélisable avec 03
- [Prompt 03 — Overlay Unreal](prompt-03.md) — Fait — dépend de 01 — vague 2, parallélisable avec 02
- [Prompt 04 — Finalisation](prompt-04.md) — Fait — dépend de 02, 03 — essai en jeu
