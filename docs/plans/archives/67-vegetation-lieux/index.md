# Chantier « vegetation-lieux » — index

Orchestrateur : Haiku, thinking low

Objectif : la végétation de Long Beach (Californie) et de Road Atlanta (Géorgie, Piémont) est celle des lieux réels, avec huit nouvelles essences ; Daytona et Sebring sont ramenés à leur flore. Un contrôle (`check_flore.py`) l'impose et le skill `import-circuit` l'utilise.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 67-vegetation-lieux

## Règles communes

- Branche `feature/vegetation-lieux`, un seul worktree. Les prompts parallèles ont des fichiers distincts ; builds Blender distincts par essence (au plus 4 à la fois), un seul Godot et un seul `dotnet build` (prompts 16 et 17). Les prompts 03 à 10 ne commitent pas (prompt 17) ; 13 et 14 commitent leurs seuls chemins, en réessayant si `index.lock` est pris.
- Ordre : vague 1 (parallèle) 16, 01, 02, 11 ; vague 2 (parallèle) 03 à 10, 12, 13, 14 ; puis 17, puis 15. Aucune planche ni capture ouverte : contrôles chiffrés, l'utilisateur juge en jeu.
- `species.json` : les 8 rangs sont inscrits d'avance (prompt 16), jamais de réordonnancement (le plan 66 y ajoute aussi trois essences : en cas de conflit, garder les deux blocs ; les GLB déjà construits ne se régénèrent pas).
- Les GLB ne sont pas versionnés : rangés au magasin par `sync-assets.ps1 -Collect`. Rien vers `main` avant la finalisation.
- Validation : exception à `AGENTS.md` : scénarios ciblés (tests Python, `verify-vegetation.ps1`) à chaque prompt ; suite headless complète et `verify-quick.ps1` au dernier prompt.

## Contrats figés

- [contrat-essences.md](contrat-essences.md) : dimensions, budgets et déroulé de création d'une essence (prompts 03 à 10, intégration au 17).
- [contrat-lieux.md](contrat-lieux.md) : essences autorisées par circuit, règles de remplacement, interface de `remap_species.py` et `check_flore.py` (prompts 11 à 14).

## Acquis

- Prompt 09 : liquidambar construit en tentative 2 (seed 27), 3 variantes dans le budget, hauteur 21,3 à 23,6 m, couronne 6,1 à 6,8 m. Photos non regardées, variantes peu contrastées : à juger en jeu. Non commité : GLB et textures sans .import à collecter au prompt 17.
- Prompt 10 : caryer construit (seed 32, 3 variantes dans le budget, hauteur 24,7 à 27,3 m, couronne 8,5 à 9,1 m). Morphologie non vérifiée sur photos (sans feuillage) : à juger en jeu. Non commité : GLB et textures sans .import à collecter au prompt 17.
- Prompt 14 : Road Atlanta passe check_flore (8369 arbres) par remap seul ; place_undergrowth.py non relancé (road_frames.json absent). TYPE_HEIGHT_M complété ; laurel_oak 18, slender_oak 15 et slash_pine 24 sont des estimations, à vérifier. Essai en jeu à faire.
- Prompt 15 : docs de la flore commitées. verify-quick complet en échec : documentation (24 erreurs, dont 21 dans le README Unreal), suite headless (6 échecs), Godot paquet (fuel-menu, free-camera, center-mirror), Godot replay (stage-replay). Non vérifiés sur main ; signalés, non corrigés, à traiter dans un autre plan. Décision de l'utilisateur : clore malgré les échecs.
- Prompt 17 : 8 essences intégrées (commit e91c37b7), verify-vegetation vert sur les 4 circuits. remap_trees retirait la clé variant, que le client exige : corrigé, vegetation.json de Daytona, Long Beach et Road Atlanta régénérés. Les GLB restent dans le worktree : sync-assets.ps1 -Collect refuse en worktree, à lancer depuis le dépôt principal.
- Prompt 13 : Daytona, Sebring et Long Beach passent check_flore.py via la clé remap des configs AC (4168, 6606 et 3851 arbres). Long Beach contient canary_palm, ficus, eucalyptus et jacaranda sans leurs GLB (prompt 17). Essai en jeu à faire.
- Prompt 07 : pin à encens construit (seed 28 ; seeds 23 à 27 échouent dans _fit_hexagon), 3 variantes dans le budget, hauteur 26,8 à 27,5 m, couronne 4,4 à 5,0 m. Photos non regardées : morphologie à juger en jeu. Non commité : GLB et .import à collecter au prompt 17.
- Prompt 08 : tulipier construit (seed 23, 3 variantes dans le budget, hauteur 28,1 à 31,1 m, couronne 7,5 à 7,7 m). Les variantes ne diffèrent que de 1 à 2 triangles : distinctes mais peu contrastées, à juger en jeu. Non commité : GLB et .import à collecter au prompt 17.
- Prompt 05 : jacaranda construit (seed 7, 3 variantes dans le budget, hauteur 10,4 à 12,6 m, couronne 6,1 à 6,5 m). Non commité : 10 textures sans .import, à importer au prompt 17. Essai en jeu à faire.
- Prompt 02 : photos Commons (CC) dans RacingGame-ressources/references/arbres/{loblolly_pine,tulip_poplar,sweetgum,hickory} avec SOURCES.md. Aucune photo datée de Géorgie ; hickory sans feuillage (Commons 429), à compléter au prompt 10 si besoin.
- Prompt 04 : ficus construit (seed 17, 3 variantes dans le budget, hauteur 13,4 à 15,0 m, couronne 8,9 à 10,1 m). Non commité. Une seule photo de référence regardée : la morphologie vient des repères du prompt, à juger en jeu. `_fit_hexagon` peut échouer selon la graine.
- Prompt 06 : eucalyptus construit (seed 31, 3 variantes, budgets 12000/3500/800 respectés de peu). Non commité : GLB et .import à collecter au prompt 17. Essai en jeu à faire.
- Prompt 12 : check_flore.py (--root, --stage ; essences autorisées par circuit en dur) et remap_species.py (remap_trees, seed 67) ; extract_card_trees.py applique remap_trees si la config a une clé remap. TYPE_HEIGHT_M ne couvre que 7 essences : à compléter (loblolly_pine, laurel_oak, tulip_poplar, sweetgum, hickory) avant le prompt 14. check_flore sur le dépôt réel échoue jusqu'aux prompts 13 et 14 (attendu).
- Prompt 03 : canary_palm = données seules sur hd_palm (nfronds 36 à 44 ; au-delà de ~46 le LOD0 dépasse 10 000 triangles) ; palme pennée imitée par theta 34 et blade_r 2,3 à 2,9. Non commité : GLB et .import à collecter au prompt 17.
- Prompt 16 : registre species.json à 16 entrées, rangs 8 à 15 figés (canary_palm, ficus, jacaranda, eucalyptus, loblolly_pine, tulip_poplar, sweetgum, hickory) ; verify_vegetation.gd ignore les essences sans dossier tant qu'aucun arbre ne les utilise.
- Prompt 01 : références Commons (CC) dans RacingGame-ressources/references/arbres/{canary_palm,ficus,jacaranda,eucalyptus} avec SOURCES.md ; 10 à 13 photos par essence, certaines hors Californie (indiquées dans SOURCES.md).
- Prompt 11 : `check_flore.py` accepte `--root <racine>` en plus de `--stage <id>` ; `remap_species.py` expose `remap_trees(trees, rules, seed)` (seed 67) avec les hauteurs types et l'idempotence attendues.

## Prompts

- [Prompt 16 — Registre des rangs](prompt-16.md) — Fait — vague 1, parallélisable
- [Prompt 01 — Photos de référence, Californie](prompt-01.md) — Fait — vague 1, parallélisable
- [Prompt 02 — Photos de référence, Géorgie](prompt-02.md) — Fait — vague 1, parallélisable
- [Prompt 11 — Tests de la flore et du remplacement](prompt-11.md) — Fait — vague 1, parallélisable
- [Prompt 12 — Outils : contrôle de la flore et remplacement](prompt-12.md) — Fait — dépend de 11, 16 — vague 2, parallélisable
- [Prompt 03 — Palmier des Canaries](prompt-03.md) — Fait — dépend de 01, 16 — vague 2, parallélisable
- [Prompt 04 — Ficus](prompt-04.md) — Fait — dépend de 01, 16 — vague 2, parallélisable — essai en jeu
- [Prompt 05 — Jacaranda](prompt-05.md) — Fait — dépend de 01, 16 — vague 2, parallélisable — essai en jeu
- [Prompt 06 — Eucalyptus](prompt-06.md) — Fait — dépend de 01, 16 — vague 2, parallélisable — essai en jeu
- [Prompt 07 — Pin à encens](prompt-07.md) — Fait — dépend de 02, 16 — vague 2, parallélisable
- [Prompt 08 — Tulipier de Virginie](prompt-08.md) — Fait — dépend de 02, 16 — vague 2, parallélisable — essai en jeu
- [Prompt 09 — Liquidambar](prompt-09.md) — Fait — dépend de 02, 16 — vague 2, parallélisable — essai en jeu
- [Prompt 10 — Caryer](prompt-10.md) — Fait — dépend de 02, 16 — vague 2, parallélisable — essai en jeu
- [Prompt 13 — Daytona, Sebring et Long Beach](prompt-13.md) — Fait — dépend de 12 — vague 2, parallélisable — essai en jeu
- [Prompt 14 — Road Atlanta](prompt-14.md) — Fait — dépend de 12 — vague 2, parallélisable — essai en jeu
- [Prompt 17 — Intégration des essences](prompt-17.md) — Fait — dépend de 03, 04, 05, 06, 07, 08, 09, 10
- [Prompt 15 — Finalisation](prompt-15.md) — Fait — échecs signalés, plan clos par l'utilisateur — dépend de 13, 14, 17
