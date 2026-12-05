# Chantier « unreal-sols-vegetation » — index

Orchestrateur : Haiku, thinking low

Objectif : donner au décor Unreal des sols à couches qui se mouillent, de l'herbe en brins près de la caméra et les arbres de Sebring en Nanite, placés depuis `vegetation.json`.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 52-unreal-sols-vegetation

## Règles communes

- Une seule instance d'Unreal à la fois ; indépendant des plans 49 à 51, sauf la fusion du code du plan 46.
- Validation : exception au règlement de `AGENTS.md` ; ce plan : `build.ps1`, `build-materials.ps1`, `import-content.ps1` et les planches du prompt ; suite complète et `verify-quick.ps1 -Client all` au prompt 06.
- Rien sous `Content/` n'est commité. Un PNG ne s'ouvre que pour un « contrôle à l'œil ».

## Contrats figés

- [contrat-sols.md](contrat-sols.md) : humidité globale, maîtres de sol, re-parentage, arbres, herbe.

## Acquis
- Prompt 01 : MPC_RgWeather (OffRoadWetness) et MF_RgWetGround générés ; ARacingEnvironment::Tick écrit look.off_road_wetness et journalise RG_ENV mouille (0,129 → 0,990 sous pluie).
- Prompt 01 : rugosité bornée après le facteur (contrat, appliqué) alors que Godot borne avant ; MF_RgWetGround à brancher au prompt 02.

## Prompts

- [Prompt 01 — Humidité globale du sol](prompt-01.md) — Fait
- [Prompt 02 — Maîtres de sol et re-parentage](prompt-02.md) — À faire — dépend de 01 — essai en jeu
- [Prompt 03 — Arbres de Sebring](prompt-03.md) — À faire — dépend de 02 — essai en jeu
- [Prompt 04 — Herbe en brins](prompt-04.md) — À faire — dépend de 02 — essai en jeu
- [Prompt 05 — Coût et préréglages](prompt-05.md) — À faire — dépend de 03, 04
- [Prompt 06 — Finalisation](prompt-06.md) — À faire — dépend de 05
