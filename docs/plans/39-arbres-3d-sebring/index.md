# Chantier « arbres 3D de Sebring » — index

Orchestrateur : Haiku, thinking low

Objectif : remplacer les arbres en cartes de Sebring et les palmiers du pont par 5 essences 3D procédurales (3 variantes, 3 niveaux, imposteurs), sans couronne sur la piste, pour ≤ 3 ms GPU en Haut.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 39-arbres-3d-sebring

## Règles communes

- Lancer après la fusion du plan 37 dans `main`. Le prompt 01 fusionne `main` dans cette branche, ou s'arrête si la fusion n'a pas eu lieu.
- **`rendu`** (prompts 02 à 05) : avant `Fait`, l'orchestrateur donne les planches `artifacts/vegetation/*-planche.png` du prompt à l'utilisateur et attend son accord. Retouches : même prompt relancé avec ses remarques, arbre gardé.
- **`capture`** (prompts 06 à 09) : comme `rendu`, avec `captures/rendu-piste/<tag>-comparaison.png` et `gpu.txt`.
- Une seule instance de Blender ou de Godot à la fois : aucun prompt en parallèle. Le client lit `vegetation.json` dans le dossier du circuit, comme `materials.json`. Aucune modification de `Session`, `Physics`, `Frontend` ni `Host`.
- Validation : `AGENTS.md`, plus `python -m unittest` dans `tools/assetto_corsa` (prompt 01) et la tâche Godot `vegetation` (prompts 06 à 09).

## Contrats figés

- [contrat-vegetation-json.md](contrat-vegetation-json.md) : format, extraction des cartes, essences, dégagement de piste.
- [contrat-especes.md](contrat-especes.md) : lanceur Blender, bibliothèque, tubes, niveaux, essences, planche.
- [contrat-imposteurs.md](contrat-imposteurs.md) : cuisson 8 vues, shader.
- [contrat-affichage.md](contrat-affichage.md) : `VegetationField`, choix du niveau, shaders, table des préréglages, contrôles.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Extraction des arbres de Sebring](prompt-01.md) — À faire
- [Prompt 02 — Bibliothèque Blender et chêne de Virginie](prompt-02.md) — À faire — rendu
- [Prompt 03 — Chêne laurier et chêne élancé](prompt-03.md) — À faire — dépend de 02 — rendu
- [Prompt 04 — Palmiers Washingtonia et Sabal](prompt-04.md) — À faire — dépend de 02 — rendu
- [Prompt 05 — Cuisson des imposteurs](prompt-05.md) — À faire — dépend de 03, 04 — rendu
- [Prompt 06 — Arbres 3D dans Godot](prompt-06.md) — À faire — dépend de 01, 05 — capture
- [Prompt 07 — Imposteurs, fondus et préréglages](prompt-07.md) — À faire — dépend de 06 — capture
- [Prompt 08 — Budget GPU et réglage des distances](prompt-08.md) — À faire — dépend de 07 — capture
- [Prompt 09 — Finalisation](prompt-09.md) — À faire — dépend de 08 — capture, essai en jeu
