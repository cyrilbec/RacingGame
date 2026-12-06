# Chantier « daytona-finition » — index

Orchestrateur : Haiku, thinking low

Objectif : porter Daytona (`sportscar`) à la qualité graphique maximale (pneus, murs, glissières, poteaux, sols, chaussée, tribunes, public, infield, ouvrages, végétation), vibreurs sentis au volant, au moins 60 images/s en Haut, fichiers lourds rangés au magasin pour pouvoir supprimer le worktree.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 65-daytona-finition

## Règles communes

- Lancement après la fusion des plans 61 et 62 (prompt 01). Vague 1 : ses 11 sous-agents dans un seul message ; dépendance en échec après escalade : la signaler, lancer le prompt 12 sur le reste.
- Aucun essai ni avis demandé avant la fin ; aucune prise d'écran ouverte pour juger le rendu.
- Validation : chaque prompt lance les contrôles de sa ligne « Contrôles » avant le commit ; jamais de suite headless complète ni de `verify-quick.ps1`, même au dernier prompt (consigne utilisateur). Godot et `dotnet` : un seul processus à la fois.
- GLB modifié seulement par `build-trackside.ps1`, jamais `-Store` depuis le worktree (sauf prompt 15, dépôt principal) ; mod en lecture seule ; les autres circuits ne changent pas. Client Godot seul.
- Compte rendu de 5 lignes ; aucune fusion vers `main` avant l'essai en jeu final de l'utilisateur ; rangement des fichiers de `content/` avant de supprimer le worktree (prompt 15).

## Contrats figés

- [contrat-parallele.md](contrat-parallele.md) : worktree unique, propriétaires de fichiers, fragments, commits.
- [contrat-outils.md](contrat-outils.md) : outils hérités, inventaire, repères du circuit, règles de placement.
- [contrat-budget.md](contrat-budget.md) : préparation Godot, échecs connus, captures, budget GPU, vues.

## Acquis

- Prompt 01 : base `main`, inventaire `inventaire.tsv` (585 matériaux), repères du circuit remplis dans le contrat, road frames des 4 circuits générés.
- Contrôles 01 : check_plans OK, 72 tests trackside OK, aucun échec préexistant.
- Prompt 04 : `walls` = jointSpacing 3.0, top 1.05 (jersey 1,08 m, blocs 1,0 m), wear 1.0, albedoMax 0.46 (cement_001 et impact_001 ont une texture 4x4 blanche) ; `look.exposure` 0.95 dans le fragment (le 10 ne doit pas l'écraser à la fusion).
- Prompt 04 : `barr_twall_new_001_diff` et `co_twall_belt_001_diff` sont des murs de pneus : exclus de `walls` ; `top` unique pour tout le jeu de matériaux (lakewall 3,65 m et cement_002 3,04 m inclus).
- Prompt 09 : fragment à 6 familles (vitrage 4, tole 9, crepi 44, toile 11, metal 22, vehicule 28 matériaux), `familiesMinQuality` « Haut ». Pas de `pole` ni `light_tower` instanciés.
- Prompt 09 : laissés tels quels : `Material #nnn`, `rgba…`, atlas peints `bldg_*`, `veh_*_tires`, `veh_rv_awning_*`, `orange_light`.
- Prompt 07 : `ribbons.json` de Daytona = 99 `patch` + 70 `stain` (graine fixe, matériau stands `road_dayt_concrete_001_diff`, stations 0-700 et 5400-5740) ; `dressing/daytona_patches.json` (ac_ml_2/ac_ml_3, patchEvery 40).
- Prompt 07 : `roadLook` albedo 0,78/0,72, rugosité 0,88/0,9 ; `multilayer` ac_ml_2/3 detailStrength 1,4. `concrete_001` et `rumbconcrete_001` ne sont pas dans `road_materials.json` : à vérifier en Godot au prompt 12.
- Prompt 06 : fragment = `hiddenNodes` `^(SKIDS|BBgrass)-` (chaîne unique, à fusionner au prompt 12), `grass` (style 2, tint 0,3), `soil` (3 matériaux), `multilayer` ac_ml_0/1/4 (detailStrength 1,2, rugosité 0,9). `drymud_002` passe en sol sans code (`soil.match`). GRASS_FIELD_01 : 477 402 cartes masquées (-954 k tris). `grass.maxLuma` et `backlight` ne touchent aucun matériau de Daytona : à juger en jeu.
- Prompt 02 : fragment `p02.lot.json` (objects.tyreMaxCell [0.3,0.95], familles BARR_TWALL_NEW_001_DIFF et CO_TIRE_002_DIFF en `tyres`) à fusionner dans `lots/daytona.json` au prompt 12 : 3824 instances `tyre`, 403 203 triangles retirés (88,6 %), p95 0,000 m.
- Prompt 02 : sangles `co_twall_belt_001_diff` (~44 k triangles) et 44 rondelles/fragments laissés d'origine, voulu.
- Prompt 03 : `barr_dayt_poles_diff` = poteaux de catchfence (4338) + 28 860 boulons ou colliers (72 % des triangles) ; seuls 1675 poteaux (limite 80 m) remplacés, -53 509 triangles. Famille grillage sur 14 matériaux.
- Prompt 03 : armco applicable seulement à `GUARDRAIL_001_WHITE_DIFF` (-37 908 triangles) ; images « NULL » non clé-ables, glissières bluewhite (224 k triangles) non traitées. Option écrite dans `p03.demande.md` pour le prompt 02 (petites pièces près des poteaux, flèches de virage).
- Prompt 08 : `replacesMaterials` 6 -> 9 (+ feuillus `laurel_oak` hauteur mini 4 m, + `scrub` 3 m) ; 711 -> 819 arbres (+64 laurel_oak, +44 scrub), les 711 d'origine identiques. Clé `lateCards` dans l'extraction. `treewall_001` à `003` non remplacés (bandes d'horizon). Fragment `vegetation.alphaFloor` 0.25 à concaténer au prompt 12.
- Prompt 13 : `daytona_horizon.json` (sous-bois `under`, `pines`, `ring` 2500 max, `treeRange` [12, 420]) ; `place_undergrowth.py` gagne `blockedGround` et `ringKeepOutM` (20 m). Essai sans `trackside.json` ni `dressing.json` : à refaire au prompt 12 (sous-bois 1200 buissons, anneau 2500 arbres).
- Prompt 05 : Daytona = 23 bandes de dents (627,8 m, 618,5 m², stations 673 à 4033, coude max 2,73°, 1 bande en dévers > 10°) ; `kerbs.teethV` accepte un dict matériau -> bandes. `rumble_square` exclu (bosses 3D), `beton` (crosshatch) gardé. Scénario `dents : daytona` ajouté ; ligne `stage:daytona` du scénario `json` à recaler au prompt 12.
- Prompt 11 : 4187 instances (tribunes 3360, infield 5 grappes, paddock 2 grappes, foule 140, commissaires 5) ; plafond `cap` 650 par tribune montante, 90 par basse. Drapeaux en `p11.materials_look.json` (`flagNodes`). Stands à relire au prompt 12 (hauteurs jugées sur le sol du GLB).
- Prompt 10 : aucun ouvrage ne couvre la piste de Daytona (`survey_overpasses.py`, relevé en moins de 5 s) ; tunnel à 47 m de l'axe, `fandeck` à 85-166 m : pas de clés `underpasses`, `lights`, `underpassCasters`. Fragment `p10.materials_look.json` (règle `metal`, `fandeckstairs_002`) à concaténer au prompt 12.
- Prompt 12 : `trackside.json` 6 266 instances, 494 620 triangles retirés ; dents +486 046 triangles (23 bandes) ; `vegetation.json` +3 349 (sous-bois 539, non 1 200). Fragments fusionnés et supprimés. Échec `architecture` (taille des fichiers : `VehicleSimulator.Tires.cs`, `VehiclePackageDefinition.cs`, `GrassBlades.cs`, non touchés) annoncé préexistant, à vérifier. À surveiller au 14 : dalles `road_dayt_concrete_001` et `rumbconcrete_001` absentes de `road_materials.json`.
- Prompt 14 : 19 vues Daytona mesurées à 3440×1440 Haut, toutes ≤ 16,7 ms (maximum tour11 16,1 ms, marge 0,6 ms ; tour04 14,4 ms ; le reste 9,9 à 12,9 ms) : ni ablation ni correction. Revue sans défaut. Échec `architecture` préexistant (fichiers absents du diff). Stations `virage1`, `stands`, `tribunes` à recaler si le cadrage déçoit.
- Prompt 15 : validations (`dents`, `frontière`, unittest trackside, check_plans) : `architecture` et `check_docs` en échec, tous deux hors plan (voir compte rendu). Essai en jeu validé par l'utilisateur. Suite complète et `verify-quick` non lancés (consigne utilisateur).

## Prompts

- [Prompt 01 — Base, worktree et inventaire](prompt-01.md) — Fait
- [Prompt 02 — Murs de pneus instanciés](prompt-02.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 03 — Poteaux, clôtures et glissières](prompt-03.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 04 — Murs béton et affiches](prompt-04.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 05 — Vibreurs à dents](prompt-05.md) — Fait — dépend de 01 — vague 1, parallélisable — essai en jeu
- [Prompt 06 — Herbe, sable et sols](prompt-06.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 07 — Chaussée et voie des stands](prompt-07.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 08 — Arbres, buissons et palmiers](prompt-08.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 09 — Bâtiments, véhicules et mobilier de bord](prompt-09.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 10 — Tunnel, passerelles et ouvrages](prompt-10.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 11 — Tribunes, public, infield et paddock](prompt-11.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 13 — Lisières, sous-bois et horizon](prompt-13.md) — Fait — dépend de 01 — vague 1, parallélisable
- [Prompt 12 — Intégration de la vague 1](prompt-12.md) — Fait — dépend de 02, 03, 04, 05, 06, 07, 08, 09, 10, 11, 13
- [Prompt 14 — Preuves, performance et revue](prompt-14.md) — Fait — dépend de 12
- [Prompt 15 — Finalisation, essai en jeu et rangement](prompt-15.md) — Fait — dépend de 14 — essai en jeu
