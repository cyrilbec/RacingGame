# Chantier « arbres HD » — index

Orchestrateur : Haiku, thinking low

Objectif : refaire `laurel_oak`, `slender_oak`, `washingtonia` et `sabal` avec le procédé HD du chêne de Virginie, un prompt par arbre, d'après les photos de l'utilisateur.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 59-arbres-hd

## Règles communes

- Photos d'un arbre à déposer avant son prompt dans `C:\Projets\RacingGame-ressources\references\arbres\<essence>\` ; absentes : `Bloqué (information manquante)`, les autres arbres continuent.
- Un seul prompt à la fois (une instance de Blender et de Godot).
- Chaque arbre terminé est livré dans `main` par son prompt, puis poussé (demande de l'utilisateur ; exception à « jamais sur main »).
- Validation : exception à `AGENTS.md` ; ce plan : ni suite headless complète ni `verify-quick`, même en finalisation.
- Aspect jugé sur la planche Blender, sans capture en jeu ; l'utilisateur juge en jeu.

## Contrats figés

- [contrat-procede.md](contrat-procede.md) : règles du procédé, budgets, dimensions, textures, leçons de rendu.
- [contrat-arbre.md](contrat-arbre.md) : déroulé d'un arbre, photos, contrôles, livraison dans `main`.

## Acquis

- Prompt 01 : `hd_tree`/`hd_textures` paramétrables par PARAMS (défauts = chêne, oracle live_oak identique), mousse facultative (`moss_tufts` 0), `trunk_straight` pour un tronc droit ; `tools/godot/verify-vegetation.ps1` contrôle les 4 circuits (prérequis : solution compilée, `godot --import` fait, mipmaps actifs).
- Prompt 05 : sabal HD par données seules sur `hd_palm.py` (22 palmes, jupe 5 à 10) ; `palm.py` retiré ; variante 2 limitée à 10 palmes de jupe pour le budget LOD1 de 700.
- Prompt 04 : `hd_palm.py` (socle palmier : tronc à cicatrices, palmes costapalmées, jupe sèche, LOD via `LODS`) ; une essence palmier ne fournit que `PARAMS` et `make_materials`/`build_variant`. Washingtonia : seuils de variante 2 (29 palmes + jupe 20) pour le budget LOD1 de 1100 ; `sabal` devra viser 9000/700/200 avec peu de palmes.
- Prompt 03 : `slender_oak` (Quercus nigra) en HD par données seules (fût droit, dôme ovoïde, feuille spatulée), socle inchangé ; `crownRadiusM` mesuré à 6,3 m contre 5 m visés (cartes de bout), graine 7.
- Prompt 02 : `hd_tree` accepte `dome`, `sinuate`, `fork_elev`, `limb_zcap` (défauts = chêne) ; un échec de `_fit_hexagon` se corrige en changeant la graine de l'essence (12 pour laurel_oak) ; `build-vegetation.ps1` écrit les `.import` en PS 5.1.

## Prompts

- [Prompt 01 — Socle feuillu et contrôle végétation](prompt-01.md) — Fait
- [Prompt 02 — Chêne laurier](prompt-02.md) — Fait — dépend de 01 — essai en jeu
- [Prompt 03 — Chêne élancé](prompt-03.md) — Fait — dépend de 01 — essai en jeu
- [Prompt 04 — Washingtonia et socle palmier](prompt-04.md) — Fait — dépend de 01 — essai en jeu
- [Prompt 05 — Sabal](prompt-05.md) — Fait — dépend de 04 — essai en jeu
- [Prompt 06 — Finalisation](prompt-06.md) — À faire — dépend de 02, 03, 05
