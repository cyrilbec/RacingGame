# Chantier « rendu de la piste » — index

Orchestrateur : Haiku, thinking low

Objectif : rendu de piste haut de gamme (asphalte scanné, gomme et eau opaques avec reflets, ciel et nuages dynamiques, GI, post-traitement, grains), Haut ≤ 7 ms GPU en 1080p. Chaque étape visuelle est validée par l'utilisateur sur planche.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 37-rendu-piste

## Règles communes

- **Prompt marqué `capture`** : avant de le passer `Fait`, l'orchestrateur donne à l'utilisateur les liens `captures/rendu-piste/<tag>-comparaison.png` et `gpu.txt`, puis attend son accord. Retouches : relancer le même prompt avec ses remarques, arbre gardé.
- Planches : `./tools/capture-track-render.ps1 -Tag <tag> -Compare <tag précédent>` (Haut), puis la même chose avec `-ultra` et `-Quality Ultra` ; tags fixés dans chaque prompt.
- Avant le prompt 05 : le plan 34 (`feature/import-ac-tracks`) doit être fusionné dans cette branche ; sinon, s'arrêter et le demander à l'utilisateur.
- Client : `FrameView`, `HostBuffers` et `SessionInfo` seulement. La seule extension de frontière prévue est le prompt 09.
- Validation : `AGENTS.md` ; en plus, tests unittest de `tools/road_uv` pour les prompts 04 et 05.

## Contrats figés

- [contrat-capture-piste.md](contrat-capture-piste.md) : outil de capture, vues, planche.
- [contrat-qualite.md](contrat-qualite.md) : `RenderQualitySettings`, table des préréglages, budget GPU.
- [contrat-uv-route.md](contrat-uv-route.md) : repères exportés, projection, cuisson `TEXCOORD_1`, `road_materials.json`.
- [contrat-etat-route.md](contrat-etat-route.md) : uniformes globaux de l'état de route, `RoadState.gdshaderinc`, `RoadSurface`.
- [contrat-asphalte.md](contrat-asphalte.md) : textures CC0, pavage hexagonal, variations, anti-crénelage spéculaire.
- [contrat-nuages.md](contrat-nuages.md) : champs météo publiés, couverture, ciel, ombres de nuages.
- [contrat-post.md](contrat-post.md) : chaîne du compositeur, flou de mouvement, mirage.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Outil de capture de piste et référence](prompt-01.md) — À faire — capture
- [Prompt 02 — Préréglages de qualité](prompt-02.md) — À faire — dépend de 01
- [Prompt 03 — Netteté et exposition automatique](prompt-03.md) — À faire — dépend de 02 — capture
- [Prompt 04 — Repères de route exportés et projection Python](prompt-04.md) — À faire
- [Prompt 05 — Cuisson des GLB, import AC refait et Imola traité](prompt-05.md) — À faire — dépend de 04
- [Prompt 06 — Gomme et eau dans le matériau opaque](prompt-06.md) — À faire — dépend de 03, 05 — capture
- [Prompt 07 — Asphalte : granulats, pavage hexagonal, variations](prompt-07.md) — À faire — dépend de 06 — capture
- [Prompt 08 — Vibreurs : relief, usure, gomme](prompt-08.md) — À faire — dépend de 07 — capture
- [Prompt 09 — Nuages et température de l'air dans FrameView](prompt-09.md) — À faire
- [Prompt 10 — Ciel dynamique et nuages volumétriques](prompt-10.md) — À faire — dépend de 08, 09 — capture
- [Prompt 11 — Chaîne de post-traitement et ombres de nuages](prompt-11.md) — À faire — dépend de 10 — capture
- [Prompt 12 — SDFGI et brouillard volumétrique](prompt-12.md) — À faire — dépend de 11 — capture
- [Prompt 13 — Flou de mouvement](prompt-13.md) — À faire — dépend de 12 — capture
- [Prompt 14 — Mirage de chaleur](prompt-14.md) — À faire — dépend de 13 — capture
- [Prompt 15 — Billes et débris instanciés](prompt-15.md) — À faire — dépend de 14 — capture
- [Prompt 16 — Finalisation](prompt-16.md) — À faire — dépend de 15 — capture
