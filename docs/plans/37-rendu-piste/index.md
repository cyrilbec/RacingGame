# Chantier « rendu de la piste » — index

Orchestrateur : Haiku, thinking low

Objectif : rendu de piste haut de gamme, Haut ≤ 7 ms GPU en 1080p, chaque étape validée sur planche. Seul le prompt 05 écrit dans un GLB.

## Lancement

> /launch-plan 37-rendu-piste

## Règles communes

- **`capture`** : avant `Fait`, planche et `gpu.txt` soumis à l'utilisateur ; retouches : même prompt relancé, arbre gardé.
- Planches : `./tools/capture-track-render.ps1 -Tag <tag> -Compare <avant>` (Haut), puis `-Quality Ultra` (tags `-ultra`) ; tags donnés par chaque prompt.
- Prompt 05 : plan 34 (`feature/import-ac-tracks`) fusionné dans cette branche, sinon s'arrêter et le demander.
- Client : `FrameView`, `HostBuffers`, `SessionInfo`. Extension de frontière : prompt 09.
- Validation : `AGENTS.md`, unittest `tools/road_uv`.

## Contrats figés

- [contrat-capture-piste.md](contrat-capture-piste.md)
- [contrat-qualite.md](contrat-qualite.md)
- [contrat-uv-route.md](contrat-uv-route.md)
- [contrat-etat-route.md](contrat-etat-route.md)
- [contrat-asphalte.md](contrat-asphalte.md)
- [contrat-nuages.md](contrat-nuages.md)
- [contrat-post.md](contrat-post.md)
- [contrat-familles.md](contrat-familles.md)
- [contrat-ombres-lointaines.md](contrat-ombres-lointaines.md)

## Acquis

- Prompt 01 : vibreur st 0.5 ; pont st 0.9275.
- Prompt 02 : `user://render_quality.cfg`.
- Prompt 03 : AutoExposureScale 0,4.
- Prompt 06 : `road_state_apply` ; p95 0,046 m.
- Prompt 07 : asphalt_02.
- Prompt 08 : kerb up ≥ 0,6.
- Prompt 05 : cuisson Imola 3,6 s, Sebring 8,4 s.
- Prompt 04 : repères Imola 2478, Sebring 2927.
- Prompt 09 : CloudCover01, AirTemp.
- Prompt 10 : nuages 24/4 pas.
- Prompt 11 : ombre nuages.
- Prompt 12 : SDFGI Ultra ; gpu mouillé 7,26.
- Prompt 13 : flou.
- Prompt 14 : mirage.
- Prompt 15 : billes 12–24 mm.
- Prompt 17 : sondes Haut 100 m.
- Prompt 18 : familles Ultra seul.
- Prompt 19 : feuillage Ultra seul.
- Prompt 20 : far_height Imola, Sebring.
- Prompt 21 : ombres lointaines.

## Prompts

- [Prompt 01 — Capture de piste et référence](prompt-01.md) — Fait — capture
- [Prompt 02 — Préréglages de qualité](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Netteté et exposition automatique](prompt-03.md) — Fait — dépend de 02 — capture
- [Prompt 04 — Repères de route et projection](prompt-04.md) — Fait
- [Prompt 05 — Cuisson des GLB et import AC](prompt-05.md) — Fait — dépend de 04
- [Prompt 06 — Gomme et eau dans le matériau opaque](prompt-06.md) — Fait — dépend de 03, 05 — capture
- [Prompt 07 — Asphalte](prompt-07.md) — Fait — dépend de 06 — capture
- [Prompt 08 — Vibreurs : relief, usure, gomme](prompt-08.md) — Fait — dépend de 07 — capture
- [Prompt 09 — Nuages et température dans FrameView](prompt-09.md) — Fait
- [Prompt 10 — Ciel dynamique et nuages volumétriques](prompt-10.md) — Fait — dépend de 08, 09 — capture
- [Prompt 11 — Chaîne de post-traitement et ombres de nuages](prompt-11.md) — Fait — dépend de 10 — capture
- [Prompt 12 — SDFGI et brouillard volumétrique](prompt-12.md) — Fait — dépend de 11 — capture
- [Prompt 13 — Flou de mouvement](prompt-13.md) — Fait — dépend de 12 — capture
- [Prompt 14 — Mirage de chaleur](prompt-14.md) — Fait — dépend de 13 — capture
- [Prompt 15 — Billes et débris instanciés](prompt-15.md) — Fait — dépend de 14 — capture
- [Prompt 17 — Sondes de reflet](prompt-17.md) — Fait — dépend de 15 — capture
- [Prompt 18 — Familles hors route](prompt-18.md) — Fait — dépend de 17 — capture
- [Prompt 19 — Feuillage animé](prompt-19.md) — Fait — dépend de 18 — capture
- [Prompt 20 — Champ de hauteur](prompt-20.md) — Fait — dépend de 01, 05
- [Prompt 21 — Ombres lointaines](prompt-21.md) — Fait — dépend de 19, 20 — capture
- [Prompt 22 — Étalonnage et finition](prompt-22.md) — À faire — dépend de 21 — capture
- [Prompt 16 — Finalisation](prompt-16.md) — À faire — dépend de 22 — capture
