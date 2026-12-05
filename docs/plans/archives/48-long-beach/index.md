# Chantier « long-beach » — index

Orchestrateur : Haiku, thinking low

Objectif : Long Beach, tracé IMSA, jouable au niveau de Sebring (tour propre, murs, arbres 3D, matériaux).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 48-long-beach

## Règles communes

- Branche issue de `feature/daytona` : le plan 47 doit être terminé avant le prompt 01, qui fusionne son état final.
- Le mod `C:\Projets\RacingGame-ressources\ac_tracks\long_beach_2024` est en lecture seule ; GLB et textures vont au magasin, jamais dans git.
- Worktree neuf : `./tools/content/sync-assets.ps1` avant tout contrôle ; Godot : `RACINGGAME_GODOT` = console du dépôt principal (`C:\Projets\RacingGame\Godot_exe\`).
- Aucun changement de physique ni de FFB : Imola, Sebring et Daytona restent identiques au bit.
- Validation : chaque prompt se limite à ses contrôles ciblés ; suite complète et Godot au prompt 06.

## Contrats figés

- [contrat-import.md](contrat-import.md) : identité, carte des surfaces, commande d'import, résultat attendu, contrôle de `physics_road_surface.kn5`.
- [contrat-arbres.md](contrat-arbres.md) : liste CSP, inventaire, règle de choix R2/AUCUN, production.

## Acquis

- Prompt 01 : `surface-maps/long_beach.json` créé ; ligne « absent du mod, ignoré » dans `model_files` ; `long_beach` ajouté aux listes de `tools/godot` et à la doc (`capture_track_views.json` reporté au prompt 05).
- Prompt 01 : préalable « plan 47 terminé » levé (utilisateur : tout est commit sur Daytona) ; `feature/daytona` fusionnée, finalisation 47 non faite.
- Prompt 02 : route 3 191,6 m, aucun avertissement, 21 979 obstacles (Imola 12 478, coût en jeu non mesuré), GLB 954,5 Mio, départ 35 m (porte demi-largeur 16 m), passages 1 655,8 et 2 737,4 m ; `unknownSurfaceKeys` et `droppedMeshKeys` vides.
- Prompt 02 : `physics_road_surface.kn5` à 578,1 m sous la route, exclu ; `OFFTRACK` ajouté au contrat (Asphalt) ; `json` sur `stage:daytona` en échec préexistant (à recaler) ; import Godot planté 2 fois sur worktree neuf avant de passer.
- Prompt 03 : règle R2 (escalade Opus) : cartes seules remplacées (682 arbres), palmiers et pins 3D du mod gardés, `clearanceM` 2 m ; liste CSP abandonnée (placement indépendant, repère juste) ; `kn5Groups` 2330, `cardGroups` 772, `groups3D` 694, `cspMatched` 96/328.
- Prompt 03 : clés `weldCards`, `cardSpecies` à `null`, `clearanceM` à coder au prompt 04 ; extraction Daytona en échec préexistant (`roadCheck` `ac_ml_1`).
- Prompt 04 : 682 arbres (washingtonia 337, laurel_oak 195, sabal 69, slender_oak 65, live_oak 16), 0 retiré, 0 basculé, 16 avec `rMaxM` < 2,5 m, asphalte 2,24 m, hauteurs p10/p50/p90 6,75/13,53/17,68 m.
- Prompt 04 : `verify_vegetation` PASS (Sebring 3099, Long Beach 682), 0 couronne dans le couloir, dégagement minimal 1,50 m ; essai visuel en jeu à faire.
- Prompt 05 : `FAMILLES long_beach beton=125 metal=16 pneus=23` ; planche `capturesendu-piste\lb05-planche.png` ; `capture-track-render.ps1` échoue si sa sortie est redirigée (`*>`, PowerShell 5.1).
- Prompt 05 : défauts restants : bannières sur grillage semi-transparentes, mouchetis autour des couronnes, palmiers sombres et feuillages pâles à l'épingle, murs blancs surexposés, fontaine peu visible, couronnes de palmiers du mod à contrôler de près.

## Prompts

- [Prompt 01 — Base, surfaces et listes de circuits](prompt-01.md) — Fait
- [Prompt 02 — Import de Long Beach](prompt-02.md) — Fait — dépend de 01 — essai en jeu
- [Prompt 03 — Inventaire des arbres](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Arbres 3D](prompt-04.md) — Fait — dépend de 03 — essai en jeu
- [Prompt 05 — Matériaux et planche de rendu](prompt-05.md) — Fait — dépend de 04 — essai en jeu
- [Prompt 06 — Finalisation](prompt-06.md) — Fait — dépend de 05 — essai en jeu. Suite headless complète et `verify-quick.ps1` complet non lancés (consigne de l'utilisateur) ; contrôles ciblés passés : `json|frontière` (échec `json` sur `stage:daytona` : données Daytona identiques à `feature/daytona`, seule la ligne `stage:long_beach` diffère, non rejoué sur la branche), `stage:long_beach` (exit 0), unittest assetto_corsa (53 tests OK), `verify_vegetation` long_beach (682 arbres, PASS), `check_plans` (0 erreur, 6 avertissements).
