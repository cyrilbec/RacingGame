# Chantier « unreal-latence » — index

Orchestrateur : Haiku, thinking low

Objectif : sous Unreal, Reflex, résolution dynamique, MegaLights et sortie HDR, chacun réglable ou désactivable dans les options graphiques du lanceur, avec la latence et la cadence journalisées en conduite.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 95-unreal-latence

## Règles communes

- Tout est propre à Unreal : aucun code Godot, aucun nouveau membre d'interface du contrat.
- Compilation par `./tools/unreal/build.ps1` ; un seul prompt à la fois (même cible Unreal).
- Pas de lancement du jeu ni de capture par les agents : l'utilisateur juge à l'écran, au prompt 07.
- Validation : règle de `AGENTS.md`.

## Contrats figés

- [contrat-reglages.md](contrat-reglages.md) : les quatre `HostRenderSetting` (46 à 49) et leurs branchements.
- [contrat-module.md](contrat-module.md) : espace de noms `RacingPerf`.
- [contrat-mesure.md](contrat-mesure.md) : ligne de journal `RG_PERF`.

## Acquis

- Prompt 01 : quatre réglages Unreal (rangs 46 à 49) au contrat, catalogue et en-tête C ; module RacingPerf créé (accesseurs, IsOffline, Apply vide) ; build Unreal et scénarios RG_ONLY verts.
- Prompt 02 : RacingPerf::Sample (appelée par DrawHUD hors pause) journalise RG_PERF toutes les 5 s ; Apply mémorise qualité et cible ; un en-tête moteur rejeté en C4061 s'ajoute à RacingGameStrict.h avant le pragma.
- Prompt 03 : Reflex découplé de bFrameGen ; Apply règle t.Streamline.Reflex.Enable/Mode (génération d'images force au moins 1, hors ligne 0) ; RG_PERF journalise la valeur appliquée.
- Prompt 04 : Apply règle r.DynamicRes.* (OperationMode 2, plafond = r.ScreenPercentage, plancher min(50, plafond), budget 1000/cible ; mode 0 hors ligne ou cible 0), noms vérifiés par RacingGame.Render.Settings.
- Prompt 05 : r.MegaLights.EnableForProject dans DefaultEngine.ini ; RacingPerf::Apply règle Post->Settings.bMegaLights selon Quality (== 1), lumières inchangées ; build Unreal vert.
- Prompt 06 : r.AllowHDR=1 ; RacingPerf::Apply active la sortie HDR (écran compatible, hors ligne exclu), coupe alors la LUT et compose le HUD à part (r.HDR.UI.CompositeMode/Level) ; RG_PERF hdr= donne les nits actifs ; build Unreal vert.
- Prompt 07 : README Unreal « Latence et affichage » ; tests headless et coûts GPU écartés sur décision de l'utilisateur ; échecs de verify-quick non comparés à main.

## Prompts

- [Prompt 01 — Réglages au lanceur et module vide](prompt-01.md) — Fait
- [Prompt 02 — Journal de mesure RG_PERF](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Reflex indépendant de la génération d'images](prompt-03.md) — Fait — dépend de 02 — essai en jeu
- [Prompt 04 — Résolution dynamique](prompt-04.md) — Fait — dépend de 02 — essai en jeu
- [Prompt 05 — MegaLights](prompt-05.md) — Fait — dépend de 02 — essai en jeu
- [Prompt 06 — Sortie HDR](prompt-06.md) — Fait — dépend de 02 — essai en jeu
- [Prompt 07 — Finalisation](prompt-07.md) — Fait — dépend de 03, 04, 05, 06
