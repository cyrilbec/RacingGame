# Chantier « long-beach-finition » — index

Orchestrateur : Haiku, thinking low

Objectif : porter Long Beach à la qualité graphique maximale (palmiers, murs, grillages, chaussée, façades, eau, parcs, public, ponts), vibreurs sentis au volant, au moins 60 images/s en Haut.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 61-long-beach-finition

## Règles communes

- Vague 1 : lancer ses 11 sous-agents dans un seul message ; vague 2 : les deux ensemble. Une dépendance en échec après escalade : la signaler, lancer le prompt 21 sur le reste.
- Aucun essai ni avis demandé avant la fin ; prompt 15 ou 16 bloqué par le plan 60 : continuer avec 18 et 20, sans question ni escalade.
- Validation : chaque prompt lance ses contrôles, ceux de sa ligne « Contrôles », dans son sous-agent avant le commit, et itère jusqu'au vert. Contrôles ciblés seulement : jamais de suite headless complète ni de `verify-quick.ps1`, même au dernier prompt (consigne utilisateur). Godot et `dotnet` : un seul processus à la fois dans le worktree.
- GLB modifié seulement par `build-trackside.ps1`, jamais `-Store` depuis le worktree ; mod en lecture seule ; les autres circuits ne changent pas. Client Godot seul.
- Compte rendu de 5 lignes ; aucune fusion vers `main` avant l'essai en jeu final de l'utilisateur.

## Contrats figés

- [contrat-parallele.md](contrat-parallele.md) : worktree unique, propriétaires de fichiers, fragments, commits.
- [contrat-outils.md](contrat-outils.md) : outils hérités du plan 60 et règles de placement.
- [contrat-budget.md](contrat-budget.md) : préparation Godot, captures, budget GPU, vues.

## Acquis

- Prompt 01 : base 3f4efc0a (`racinggame-github/main`, plan 60 inclus) ; inventaire écrit (`inventory_glb.py`, colonnes dans contrat-outils.md) ; dossier `fragments/` créé.
- Prompt 01 : Long Beach n'a ni `lots/long_beach.json` (prompt 09) ni clé `trackside` dans sa recette (fichier du prompt 03) ; ni kerbs, trackside, ribbons, dressing ; `materials_look.json` sans `familiesMinQuality`.
- Prompt 10 : famille `tyres` retenue pour l'image TIRES (stations 500 à 2850 m) ; wheel_004 et marques Tyres_*/tyres_add2 écartés ; piles irrégulières gardées par le code.
- Prompt 11 : comptes sur l'inventaire (règles actuelles + fragment p11) : vitrage 57, crépi 202, béton 41, tôle 14, toile 16, métal 13, pneus 20 ; contrôle `python -I fragments/p11.comptes.py` ; `verify_stage_materials.gd` et jugement sur captures reportés au prompt 21.
- Prompt 11 : vitrage = 57 matériaux (`glass_02` et le logo vitré, peints, exclus) ; le fragment ajoute `familiesMinQuality: "Haut"`.
- Prompt 07 : fragment `p07.materials_look.json` (famille `grillage`, `pole` en `metal`, clé `opaque` des bannières sponsor à alpha nul) ; contrôle Godot reporté au prompt 21.
- Prompt 07 : la liste `families` du fragment p07 remplace la liste complète : au prompt 21, la fusionner avec les ajouts des autres fragments (dont p11, règles en fin de `families`).
- Prompt 06 : clé `walls` (`BARR_variaton1-5`, `clean` ; albédo plafonné 0.46) active dès Haut ; blanc brûlé dû à l'albédo ; `streaks` 0.22, `look.exposure` 0.95 ; nouveau `Track/StageMaterials.Walls.cs`.
- Prompt 06 : au prompt 21, fusionner le fragment, commiter les retouches de `StageMaterials.Families.cs` (sans elles `walls` est sans effet), importer (`.uid`) ; scratchpad partagé en vague 1 : vérifier à la compilation l'absence d'éditions dupliquées (`VegetationField.cs`, shaders, `StageMaterials*.cs`).
- Prompt 14 : clé `multilayer` (grain des dalles, allées, pavés ; pelouse `ac_ml_5` en `replaceBase`) et `vegetation.alphaFloor` 0,25 ; `StageMaterials.cs` à commiter au prompt 21, README des deux clés à compléter, rendu à juger.
- Prompt 14 : `RG_ONLY` architecture en FAIL préexistant sur la taille de `GrassBlades.cs`, `VehicleSimulator.Tires.cs`, `VehiclePackageDefinition.cs` (non touchés) ; `VegetationField.cs` à la limite (500 lignes).
- Prompt 13 : clés `water` et `fountainJets` (fragment p13), `StageMaterials.ApplyWater`/`AttachFountain`, `Track/UrbanWater.gdshader` ; à commiter au prompt 21 : retouches de `StageCatalog.cs`, `SurfaceFamilies.cs`, `StageMaterials.Families.cs` ; README Track et content/stages à compléter.
- Prompt 13 : famille `coque` (`SurfaceFamily.Coque` = 9, bateaux), active en Haut via `familiesMinQuality` ; ajouter sa règle à `families` à la fusion.
- Prompt 17 : ouvrages aux stations 467, 856, 1410, 1681, 1988, tunnel 2157-2241, 2650, 2932, 3093 ; clés `underpasses`, `lights`, `underpassCasters` (fragment p17, classe `beton` ajoutée) ; 20 lampes sans ombre et 6 sondes intérieures dès Moyen.
- Prompt 17 : au prompt 21, commiter les retouches de `Gameplay/RainParticles.cs` et `Track/StageCatalog.cs` (`AddUnderpasses`) et documenter les trois clés ; sondes et fuites à juger en jeu, ondes de pluie sur chaussée abritée non traitées.
- Prompt 08 : `ribbons.json` de Long Beach : 323 rubans (`manhole` 137, `patch` 87, `crosswalk` 84, `skid` 15) ; régénérés par `build_marks.py --stage content/stages/long_beach` (ne pas lancer `build_patches.py` sur Long Beach).
- Prompt 08 : grain d'enrobé dans `fragments/p08.materials_look.json` (clé `multilayer`, à fusionner avec celle de p14) ; au prompt 21 : `p08.demande.md`, `verify_ribbons.gd`, compilation client, README ; `build_marks.py` non rejoué sur Sebring.
- Prompt 03 : 670 palmiers 3D (664 `washingtonia`, 6 `sabal`) ajoutés à `vegetation.json` (`"origin": "palms"`, 1352 arbres au total) ; 3 414 443 triangles retirés par `replace_palms.py` ; 12 palmiers proches de l'axe sous 90 % de leur hauteur.
- Prompt 03 : au prompt 21, fusionner `fragments/p03.lot.json` (clé `palms`) dans `lots/long_beach.json` avant la chaîne (la clé `trackside` de la recette l'exige) et lire `p03.demande.md` ; `verify_vegetation.gd`, cuisson et rendu reportés.
- Prompt 09 : vibreur = matériau `ac_ml_43` (`curb_new2`) ; 11 bandes aux stations 500 à 2912 m, 320 m, 367 m², pas 0,30 m, hauteur 6 mm ; clé `kerbs.axis: "component"` (à documenter au prompt 21) ; bosses déjà en 3D exclues.
- Prompt 09 : `lots/long_beach.json` créé ; au prompt 21, y fusionner `fragments/p03.lot.json` et `p10.lot.json` ; chaîne, rendu et ressenti au volant à vérifier.
- Prompt 05 : attendu 3257 instances et 904 490 triangles retirés (3087 `pole`, 59 `street_lamp`, 75 `traffic_light`, 36 `hydrant`) ; formes hétérogènes (crosses à bannières ou doubles, lanternes, potences) laissées d'origine.
- Prompt 05 : au prompt 21 (`p05.demande.md`), commiter l'accroche de `place_objects.py`, lancer `build-trackside-library.ps1` avant la chaîne, fusionner `p05.lot.json`, compléter le README.
- Prompt 21 : vague 1 intégrée (0a2afeca) ; +304 120 triangles de vibreurs, −4 416 870 (palmiers, mobilier, pneus) ; 23 517 instances de bord, 670 palmiers 3D, 323 rubans, 11 passages.
- Prompt 21 : préparer un worktree = `build-trackside-library.ps1`, chaîne, import Godot (un plantage au premier essai), lanceur de bibliothèque à nouveau, import ; `.import`/`.uid` hors vague 1 non commités.
- Prompt 21 : échecs connus non corrigés : `json` sur `stage:daytona` (aucun diff Daytona/Physics/Session), architecture « taille des fichiers », végétation Sebring (GLB absents du worktree).
- Prompt 16 : `dressing.json` = 3 823 instances dont 3 407 personnages (tous à 30 m ou plus de l'axe), 99 drapeaux animés, 25 matériaux en `vehicule` ; zone `rows` ; coût à mesurer au prompt 18 (réglage par `keep`).
- Prompt 16 : porte des 30 m : rangs avant des tribunes vides, `GrandstandsB2` b1_001 et b7_001 sans public (stations 2889 à 3136), à juger en jeu ; `verify_trackside.gd`, drapeaux et véhicules à vérifier en Godot.
- Prompt 15 : `horizon.json` = 70 tours `tower_far_a` à `d` (`place_horizon.py`) ; `vegetation.json` +899 buissons et 1600 arbres lointains, 1352 existants inchangés ; bord de mer sans objet, à juger.
- Prompt 15 : au prompt 18, `build-trackside-library.ps1` puis import et lanceur à nouveau, compilation client, `verify_trackside.gd`, `verify_vegetation.gd` ; 15 et 16 écrits en parallèle : relancer `place_horizon.py` puis `place_undergrowth.py --stage content/stages/long_beach` sur le `dressing.json` final.
- Prompt 18 : gpu_ms Haut sec 3440×1440, avant -> après : tour01 15,8->13,8 ; 02 17,1->14,7 ; 03 16,3->14,1 ; 04 19,9->16,75 ; 05 18,2->15,9 ; 06 16,0->13,2 ; 07 15,4->13,6 ; 08 19,3->16,9 ; 09 12,8->11,4 ; 10 15,5->14,4 ; tribunes 15,2->14,0 ; marina 15,2->13,5 ; façades 15,5->12,7 ; tour04 et tour08 restent au-dessus de 16,7 (non bloquant) ; mesures sous Bureau à distance.
- Prompt 18 : en Haut seul, `vegetation.haut` 25/70/180 m, `shadowLod` 1, `look.shadowAtlasHaut` 4096 (arbres allégés plus tôt, ombres moins fines : à juger en jeu).
- Prompt 18 : les GLB `saw_palmetto`, `scrub`, `slash_pine` manquent au magasin et au dépôt principal ; à générer (`build-vegetation.ps1 -Species <id> -NoImpostor`, import) puis ranger (`sync-assets.ps1 -Collect`) au prompt 20.

## Prompts

- [Prompt 01 — Base, worktree et inventaire](prompt-01.md) — Fait
- [Prompt 03 — Palmiers : washingtonia HD](prompt-03.md) — Fait — dépend de 01 — vague 1, parallélisable — essai en jeu
- [Prompt 05 — Mobilier urbain instancié](prompt-05.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 06 — Murs béton](prompt-06.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 07 — Grillages et bannières](prompt-07.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 08 — Chaussée de ville](prompt-08.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 09 — Vibreurs à dents](prompt-09.md) — Fait — dépend de 01 — vague 1, parallélisable — essai en jeu
- [Prompt 10 — Pneus aux échappatoires](prompt-10.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 11 — Façades et vitrages](prompt-11.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 13 — Marina et fontaine](prompt-13.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 14 — Parcs et sols](prompt-14.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 17 — Passages sous les ponts](prompt-17.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 21 — Intégration de la vague 1](prompt-21.md) — Fait — dépend de 03, 05, 06, 07, 08, 09, 10, 11, 13, 14, 17
- [Prompt 15 — Horizon et massifs](prompt-15.md) — Fait — dépend de 21 — vague 2, parallélisable, attend le plan 60
- [Prompt 16 — Tribunes, public et paddock](prompt-16.md) — Fait — dépend de 21 — vague 2, parallélisable, attend le plan 60
- [Prompt 18 — Preuves et performance](prompt-18.md) — Fait — dépend de 21
- [Prompt 20 — Finalisation et essai en jeu](prompt-20.md) — À faire — dépend de 18 — essai en jeu
