# Chantier « rendu de la piste » — index

Orchestrateur : Haiku, thinking low

Objectif : rendu de piste haut de gamme (asphalte, état de route, ciel, GI, reflets, ombres lointaines, post-traitement), Haut ≤ 7 ms GPU en 1080p, chaque étape validée sur planche. Seul le prompt 05 écrit dans un GLB.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 37-rendu-piste

## Règles communes

- **`capture`** : avant `Fait`, l'orchestrateur donne `captures/rendu-piste/<tag>-comparaison.png` et `gpu.txt` à l'utilisateur et attend son accord ; retouches : même prompt relancé avec ses remarques, arbre gardé.
- Planches : `./tools/capture-track-render.ps1 -Tag <tag> -Compare <avant>` (Haut), puis `-Quality Ultra` (tags `-ultra`) ; tags donnés par chaque prompt.
- Prompt 05 : plan 34 (`feature/import-ac-tracks`) fusionné dans cette branche, sinon s'arrêter et le demander.
- Client : `FrameView`, `HostBuffers`, `SessionInfo` et fichiers du package du circuit. Seule extension de frontière : prompt 09.
- Validation : `AGENTS.md`, plus les unittest de `tools/road_uv` (prompts 04, 05).

## Contrats figés

- [contrat-capture-piste.md](contrat-capture-piste.md) : outil de capture, vues, planche.
- [contrat-qualite.md](contrat-qualite.md) : préréglages, table, budget GPU.
- [contrat-uv-route.md](contrat-uv-route.md) : cuisson `TEXCOORD_1`, `road_materials.json`.
- [contrat-etat-route.md](contrat-etat-route.md) : état de route, `RoadSurface`.
- [contrat-asphalte.md](contrat-asphalte.md) : détail d'asphalte.
- [contrat-nuages.md](contrat-nuages.md) : météo, ciel, ombres de nuages.
- [contrat-post.md](contrat-post.md) : compositeur, flou, mirage.
- [contrat-familles.md](contrat-familles.md) : familles hors route, `materials_look.json`.
- [contrat-ombres-lointaines.md](contrat-ombres-lointaines.md) : `far_height.bin`, cuisson, ombre.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Capture de piste et référence](prompt-01.md) — À faire — capture
- [Prompt 02 — Préréglages de qualité](prompt-02.md) — À faire — dépend de 01
- [Prompt 03 — Netteté et exposition automatique](prompt-03.md) — À faire — dépend de 02 — capture
- [Prompt 04 — Repères de route et projection](prompt-04.md) — À faire
- [Prompt 05 — Cuisson des GLB et import AC](prompt-05.md) — À faire — dépend de 04
- [Prompt 06 — Gomme et eau dans le matériau opaque](prompt-06.md) — À faire — dépend de 03, 05 — capture
- [Prompt 07 — Asphalte](prompt-07.md) — À faire — dépend de 06 — capture
- [Prompt 08 — Vibreurs : relief, usure, gomme](prompt-08.md) — À faire — dépend de 07 — capture
- [Prompt 09 — Nuages et température dans FrameView](prompt-09.md) — À faire
- [Prompt 10 — Ciel dynamique et nuages volumétriques](prompt-10.md) — À faire — dépend de 08, 09 — capture
- [Prompt 11 — Chaîne de post-traitement et ombres de nuages](prompt-11.md) — À faire — dépend de 10 — capture
- [Prompt 12 — SDFGI et brouillard volumétrique](prompt-12.md) — À faire — dépend de 11 — capture
- [Prompt 13 — Flou de mouvement](prompt-13.md) — À faire — dépend de 12 — capture
- [Prompt 14 — Mirage de chaleur](prompt-14.md) — À faire — dépend de 13 — capture
- [Prompt 15 — Billes et débris instanciés](prompt-15.md) — À faire — dépend de 14 — capture
- [Prompt 17 — Sondes de reflet](prompt-17.md) — À faire — dépend de 15 — capture
- [Prompt 18 — Familles hors route](prompt-18.md) — À faire — dépend de 17 — capture
- [Prompt 19 — Feuillage animé](prompt-19.md) — À faire — dépend de 18 — capture
- [Prompt 20 — Champ de hauteur](prompt-20.md) — À faire — dépend de 01, 05
- [Prompt 21 — Ombres lointaines](prompt-21.md) — À faire — dépend de 19, 20 — capture
- [Prompt 22 — Étalonnage et finition](prompt-22.md) — À faire — dépend de 21 — capture
- [Prompt 16 — Finalisation](prompt-16.md) — À faire — dépend de 22 — capture
