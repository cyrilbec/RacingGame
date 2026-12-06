# Chantier « coeur-description-scene » — index

Orchestrateur : Haiku, thinking low

Objectif : une seule copie des règles de la scène statique (matériaux, aspect, passages couverts, herbe, végétation, bord de piste, rubans, nœuds du véhicule), dans `RacingGame.Frontend/Scene`, lue par Godot et par l'import Unreal (API C v15).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 69-coeur-description-scene

## Règles communes

- Parallèle au plan 68 (fichiers distincts). Le plan 68 fusionne d'abord : rebase sur `main` avant le prompt 05, qui prend la v15.
- Transcription fidèle depuis Godot : mêmes formules, même ordre, mêmes constantes ; un écart voulu se signale, il ne se décide pas dans le prompt.
- Scénarios « frontière : équivalence scène … » intouchables après le prompt 01.
- Validation : exception au règlement de `AGENTS.md` ; chaque prompt itère sur ses `RG_ONLY` ; suite complète et `verify-quick.ps1 -Client all` au prompt 08.

## Contrats figés

- [contrat-scene.md](contrat-scene.md) : types de `Frontend/Scene` et copies dans `Host`.
- [contrat-natif-scene.md](contrat-natif-scene.md) : exports `rg_content_describe_*`, JSON, champs ajoutés au visuel du véhicule, script Python.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Types vides et scénarios d'équivalence](prompt-01.md) — À faire
- [Prompt 02 — Matériaux, aspect, passages couverts, rubans](prompt-02.md) — À faire — dépend de 01
- [Prompt 03 — Placement : hachage, herbe, végétation, bord de piste](prompt-03.md) — À faire — dépend de 02
- [Prompt 04 — Description du véhicule et copie dans l'hôte](prompt-04.md) — À faire — dépend de 03
- [Prompt 05 — Exports de description (API C version 15)](prompt-05.md) — À faire — dépend de 04
- [Prompt 06 — Godot lit la description](prompt-06.md) — À faire — dépend de 04
- [Prompt 07 — Import Unreal par la DLL, fin de RacingTscn](prompt-07.md) — À faire — dépend de 05 — essai en jeu
- [Prompt 08 — Finalisation](prompt-08.md) — À faire — dépend de 06, 07
