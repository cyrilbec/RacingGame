# Chantier « porsche-992-cup » — index

Orchestrateur : Haiku, thinking low

Objectif : Porsche 911 GT3 Cup (992) jouable, tirée du mod AC `ac_cars/bny_porsche_992_gt3_cup` (GLB, physique, son, habitacle), avec des outils AC réutilisables et un rayon de roue par essieu dans la physique.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 26-porsche-992-cup

## Règles communes

- Worktree `C:\Projets\RacingGame-porsche992`, branche `feature/porsche-992-mod` ; le mod `ac_cars/` n'est jamais commité ni modifié.
- Véhicule `porsche_992_gt3_cup` ; la GT3 R et l'AMG restent identiques au bit (empreintes sans `--update-fingerprints`, sauf ajout de l'entrée Cup).
- Outils Python : stdlib (+ Pillow déjà utilisé par `ac_visual.py`), lancés avec `-I`, chemins en argument ; sorties intermédiaires dans `artifacts/porsche-992-cup/`.
- Validation : règle de `AGENTS.md` ; exception : prompt 06 lance une fois `verify-quick.ps1 -ImportAssets` pour importer la GLB.

## Contrats figés

- [contrat-repere.md](contrat-repere.md) : repères AC, GLB, physique ; grandeurs dérivées chiffrées.
- [contrat-rayon.md](contrat-rayon.md) : rayon avant facultatif, sites par roue et frontière, cas de référence.
- [contrat-physique.md](contrat-physique.md) : correspondances `.ini`/`.lut` → manifeste, vraisemblance, aéro.
- [contrat-modele.md](contrat-modele.md) : outil kn5 → GLB, matériaux, nommage, contrôles géométriques.
- [contrat-inventaire.md](contrat-inventaire.md) : nœuds, animations, LED, textures, son du mod (rempli au prompt 01).

## Acquis

- Prompt 01 : inventaire du mod ; WIPER, SHIFT_UP, SHIFT_DW absents du kn5.
- Prompt 02 : roue libre ω = v/(R−δ), pas v/R.
- Prompt 03 : clé `internal` + `[JsonInclude]` (publique = empreinte GT3 R changée).
- Prompt 04 : suspension du mod hors plage, repli GT3 R ; `cdaBody`/`cdaWings` à confirmer au 06.
- Prompt 05 : GLB 22,9 Mo ; voies 1,587/1,551 m contre 1,671/1,599 attendus.
- Prompt 10 : revue sans correction. Répartition avant 0,414 avec pilote et carburant (tolérance ±0,01 : 0,0001 de trop, signalé).
- Prompt 09 : s = 0,862 ; Imola quasi-statique Cup 1:44.469 contre GT3 R 1:40.989 (rapport 1,0345). Tour en jeu à faire.
- Prompt 08 : habitacle (écran, 8 LED 7000-8100 tr/min, essuie-glace). Scénario Cup passe ; essai en jeu à faire.
- Prompt 07 : son en banque GT3 R ; transmission = `transmission` (4ff37dc4), pas de studioParameters moteur. Validé sans headless.
- Prompt 06 : valeurs de voie du mod gardées (écart visuel 2 à 4 cm). Import Godot : `embedded_image_handling=3` requis. Wipers, miroirs, écran, LED, audio : prompts 07-08.

## Prompts

- [Prompt 01 — Inventaire du mod](prompt-01.md) — Fait — vague 1, parallélisable avec 02
- [Prompt 02 — Rayon de roue par essieu : physique](prompt-02.md) — Fait — vague 1
- [Prompt 03 — Rayon de roue par essieu : frontière et client](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Convertisseur des données physiques AC](prompt-04.md) — Fait — dépend de 01 — vague 2, parallélisable avec 03 et 05
- [Prompt 05 — Import kn5 → GLB](prompt-05.md) — Fait — dépend de 01 — vague 2
- [Prompt 06 — Package du véhicule](prompt-06.md) — Fait — dépend de 03, 04, 05
- [Prompt 07 — Son](prompt-07.md) — Fait — dépend de 06
- [Prompt 08 — Habitacle : écran, LED, essuie-glace, rétroviseurs](prompt-08.md) — Fait — dépend de 06 — essai en jeu
- [Prompt 09 — Pneus et calage au temps au tour](prompt-09.md) — Fait — dépend de 06 — essai en jeu
- [Prompt 10 — Revue](prompt-10.md) — Fait — dépend de 07, 08, 09
- [Prompt 11 — Finalisation](prompt-11.md) — À faire — dépend de 10
