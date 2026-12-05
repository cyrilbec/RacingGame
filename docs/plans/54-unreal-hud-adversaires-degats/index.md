# Chantier « unreal-hud-adversaires-degats » — index

Orchestrateur : Haiku, thinking low

Objectif : donner au client Unreal le HUD de Godot, l'affichage des adversaires et les dégâts visibles (cibles de morphing par zone, pièces détachées).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 54-unreal-hud-adversaires-degats

## Règles communes

- Prérequis : plan 50 fusionné (API version 4, noms des zones). Une seule instance d'Unreal à la fois.
- Validation : exception au règlement de `AGENTS.md` ; ce plan : `build.ps1`, `test.ps1` et les planches du prompt ; suite complète et `verify-quick.ps1 -Client all` au prompt 05.
- Rien sous `Content/` n'est commité. Un PNG ne s'ouvre que pour un « contrôle à l'œil ».

## Contrats figés

- [contrat-hud-adversaires-degats.md](contrat-hud-adversaires-degats.md) : HUD, adversaires, dégâts (import et exécution).

## Acquis
- Prompt 01 : HUD de Godot porté dans `ARacingHud`, API v9 (`rg_frame_view` : `steering_lock_rad`, `gear_diagnostic` ; prochaine libre v10) ; non portés : `SuspensionHubView` ; pluie, aéro, pause, panne et avis non vus à l'écran.

## Prompts

- [Prompt 01 — HUD](prompt-01.md) — Fait — essai en jeu
- [Prompt 02 — Adversaires](prompt-02.md) — À faire — essai en jeu
- [Prompt 03 — Import des cibles de dégâts](prompt-03.md) — À faire
- [Prompt 04 — Dégâts à l'exécution](prompt-04.md) — À faire — dépend de 03 — essai en jeu
- [Prompt 05 — Finalisation](prompt-05.md) — À faire — dépend de 01, 02, 04
