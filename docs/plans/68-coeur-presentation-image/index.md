# Chantier « coeur-presentation-image » — index

Orchestrateur : Haiku, thinking low

Objectif : l'hôte calcule et publie à chaque image l'état de présentation que Godot calcule aujourd'hui (surface, HUD, écrans, météo, émissions, caméras) ; Godot ne fait plus qu'appliquer. `FrameView` 11, API C 14.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 68-coeur-presentation-image

## Règles communes

- Parallèle au plan 69 (fichiers distincts) ; ce plan fusionne le premier et prend la v14.
- Transcription fidèle depuis le client : mêmes formules, même ordre, mêmes constantes ; un écart voulu se signale, il ne se décide pas dans le prompt.
- Scénarios « frontière : équivalence » du prompt 02 intouchables ensuite. Publieurs sur le thread principal, jamais dans les boucles 1 000 Hz et 360 Hz.
- Validation : exception au règlement de `AGENTS.md` ; chaque prompt itère sur ses `RG_ONLY` ; banc, suite complète et `verify-quick.ps1` au prompt 09.

## Contrats figés

- [contrat-socle.md](contrat-socle.md) : `IFramePublisher`, `FrameContext`, ordre dans `Tick`, versions, table `PendingPlan68`.
- [contrat-vues.md](contrat-vues.md) : sous-vues ajoutées à `FrameView`, textures et commandes nouvelles.
- [contrat-cas.md](contrat-cas.md) : règles à transcrire, sources et constantes.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Socle, vues vides, FrameView 11 et API 14](prompt-01.md) — À faire
- [Prompt 02 — Scénarios d'équivalence (en échec)](prompt-02.md) — À faire — dépend de 01
- [Prompt 03 — Surface du véhicule et film d'eau](prompt-03.md) — À faire — dépend de 02 — essai en jeu
- [Prompt 04 — HUD et libellés du rejeu](prompt-04.md) — À faire — dépend de 02 — essai en jeu
- [Prompt 05 — Écrans de bord](prompt-05.md) — À faire — dépend de 02 — essai en jeu
- [Prompt 06 — Météo de présentation](prompt-06.md) — À faire — dépend de 02 — essai en jeu
- [Prompt 07 — Émissions, gerbes, herbe écrasée et ornières](prompt-07.md) — À faire — dépend de 02 — essai en jeu
- [Prompt 08 — CameraDirector : capot, arrière et caméras de rejeu](prompt-08.md) — À faire — dépend de 02 — essai en jeu
- [Prompt 09 — Finalisation](prompt-09.md) — À faire — dépend de 03, 04, 05, 06, 07, 08
