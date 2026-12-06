# Chantier « vent-vegetation » — index

Orchestrateur : Haiku, thinking low

Objectif : un vent issu de la météo qui anime la végétation de Godot et d'Unreal et agit sur la voiture, avec un interrupteur par effet graphique.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 63-vent-vegetation

## Règles communes

- Sans `WindSettings`, tout reste identique au bit ; les scénarios et seuils existants ne changent pas.
- Un seul `dotnet`, Godot, Blender ou Unreal à la fois dans le worktree.
- Rendu jugé à l'œil par l'utilisateur : ni planches ni captures.
- Aucune copie vers le dossier des ressources partagé avant la finalisation.

## Contrats figés

- [contrat-vent.md](contrat-vent.md) : modèle, formules, physique, replay, options météo.
- [contrat-publication.md](contrat-publication.md) : champs de `WeatherView` et repères.
- [contrat-effets.md](contrat-effets.md) : interrupteurs d'effets, masque, API native, planchers.
- [contrat-shader.md](contrat-shader.md) : formules de mouvement.
- [contrat-modele.md](contrat-modele.md) : seconde couche UV des arbres.
- [contrat-souffle.md](contrat-souffle.md) : souffle des voitures.

## Acquis

- Prompt 01 : `WindModel`, `WindSettings`, `WindSample` et `WindMode` conformes au contrat ; scénario `vent : modèle` (moyennes, azimut, rafales bornées, calme, reproductibilité au bit, 0 allocation).
- Architecture : `VehicleSimulator.Tires`, `VehiclePackageDefinition` et `GrassBlades` découpés en fichiers voisins (sans changement de code) pour repasser sous 500 lignes.
- Prompt 02 : `IWindReceiver.SetWind` (solveur joueur et adversaires) ; `PhysicsSession.ConfigureWind` évalué avant chaque pas, 0 allocation ; `ReplayConditions.Wind` (clés `wind.*`) prioritaire au rejeu ; sans vent, empreinte inchangée.
- Prompt 03 : options `weather.wind`, `weather.winddirection`, `weather.windcar` persistées ; `HostConditions.Wind` transmis au rejeu et à la composition ; rejeu garde le vent de son en-tête. Écart : défaut `HostSettings.Conditions` porte le vent `FromWeather`.
- Prompt 04 : `WeatherView` publie `WindVelocity`, `WindMeanMps`, `WindScrollMeters` (nuls sans vent) ; `FrameView` version 10 ; défilement figé en pause. IA : `AiDriver` redémarre après 2 s à l'arrêt (commit 38d775de, partagé avec toutes les courses : banc et suite complète à lancer en finalisation). Exception `FrontiereClientScenarios` (trois champs lus par aucun client avant les prompts suivants) : à retirer quand les clients les lisent.
- Prompt 05 : 22 interrupteurs `render.fx.*` (`HostRenderEffect`, actifs par défaut) ; `HostSettings.SetRenderEffect` / `IsRenderEffectEnabled` ; export natif `rg_host_render_effects` (27e) ; API version 13.
- Prompt 06 : `RenderQualitySettings.Has` lit `HostSettings.RenderEffects` et `--fx-off` ; planchers Bas/Moyen en place ; `FoliageWind` remplacé par les cinq effets de vent. Validé : `verify_stage_materials.gd` Haut et Bas (après import Godot du worktree).
- Prompt 07 : `WindField` écrit `rg_wind` et `rg_wind_scroll` à chaque image ; tronc, feuilles et imposteurs suivent le contrat-shader ; nuages dérivent dans le sens du vent (repli 45° sans vent) ; tout gardé par `if (wind)`. Validé : `verify_vegetation.gd` (Sebring) ; essai en jeu restant : Orage puis Calme, traînées, scintillement FSR2.
- Prompt 08 : feuillage des cartes AC ancré par composantes connexes (UV2 ou CUSTOM0) ; `Foliage.gdshaderinc` suit le contrat-shader ; herbe au vent sous `wind_on`. Validé : build, `verify_vegetation.gd --stage sebring`. Essai en jeu restant : murs d'arbres sans décollement du sol (Imola, Sebring), herbe au vent.
- Prompt 09 : couche UV `wind` (TEXCOORD_1) dans `hd_tree` et `hd_palm`, exportée dans les 48 GLB (16 essences, 3 LOD). Positions, triangles et normales inchangés. Validé par `tools/content/check_vegetation_wind.py` (0 échec). Note : `scrub` et `saw_palmetto` passent aussi par ces générateurs, leur couche est donc présente (contrat à corriger).
- Prompt 10 : branches au vent (UV2 : largeur, phase) dans `Vegetation.gdshader`, coupées par `WindBranches` seul ; sans UV2, aucun mouvement. Validé : build, `verify-vegetation` sebring et long_beach. Non comparé à HEAD : ERROR « RID leaked at exit » de Godot après PASS. Essai en jeu restant : chênes et palmiers à 30 m puis 150 m.
- Prompt 11 : `WakeSelector` (Host, 8 voitures les plus proches à plus de 10 m/s, sans allocation) ; `WakeField` écrit `rg_wake` et `rg_wake_count` ; `rgw_wake` branché sur arbres, cartes AC et herbe, coupé par `WindWake`. Validé : `vent : souffle`, `architecture`, `frontière`, build Godot. À vérifier : 5 « SCRIPT ERROR : Nil vers PackedVector2Array » de `verify_vegetation.gd` (Sebring), non comparés à HEAD. Essai en jeu restant : peloton le long d'une haie, caméra TV.
- Prompt 12 : client Unreal lit `rg_host_render_effects` ; `MPC_RgWind` écrit à chaque image ; `M_RgBark`, `M_RgFoliage`, `M_RgGrassBlade` compilés. `publish-host.ps1` : export `rg_host_render_effects` ajouté. Réserve : `prepare.ps1` code 1 à cause de 14 maillages vides dans `content/stages/sebring/sebring.glb` (`Bad MeshDescription`), défaut préexistant sans effet visuel, hors branche. Essai en jeu restant : échelle d'instance du tronc, phase des feuilles.
- Prompt 13 : Unreal anime branches (UV1) dans `M_RgBark` et `M_RgFoliage`, et reçoit le souffle des voitures (`WakeP0-7`/`WakeD0-7` dans `MPC_RgWind`). Validé : `build.ps1`, `build-materials.ps1` (0 erreur), `prepare.ps1 -Check`. Réserve : `bw` lu depuis le GLB source (API Python sans relecture UV). Essai en jeu restant : phase des branches (`p = 1 - UV.y`), amplitudes d'instance, souffle le long d'une haie.
- Prompt 14 (revue) : corrigés, `RacingEnvironment.cpp` (noms `WakeP/WakeD` construits une fois, plus de `FString` par image) et `VegetationImpostor.gdshader` (variable `d` renommée `lean`). Validé : `RG_ONLY="vent : |frontière|architecture"`, `verify-vegetation` Sebring. Non vérifié : compilation Unreal des corrections C++ (à faire en finalisation).

## Prompts

- [Prompt 01 — Modèle de vent et ses scénarios](prompt-01.md) — Fait
- [Prompt 02 — Vent dans la physique, la session et le replay](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Options météo du vent](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Publication du vent et tenue de l'IA](prompt-04.md) — Fait — dépend de 03 — essai en jeu
- [Prompt 05 — Interrupteurs d'effets : hôte et API native](prompt-05.md) — Fait — dépend de 04
- [Prompt 06 — Interrupteurs d'effets : client Godot](prompt-06.md) — Fait — dépend de 05
- [Prompt 07 — Godot : arbres, imposteurs et nuages au vent](prompt-07.md) — Fait — dépend de 04, 06 — essai en jeu
- [Prompt 08 — Godot : cartes AC et herbe au vent](prompt-08.md) — Fait — dépend de 07 — essai en jeu
- [Prompt 09 — Attributs de vent dans les modèles d'arbres](prompt-09.md) — Fait
- [Prompt 10 — Godot : branches et feuilles](prompt-10.md) — Fait — dépend de 07, 09 — essai en jeu
- [Prompt 11 — Godot : souffle des voitures](prompt-11.md) — Fait — dépend de 08, 10 — essai en jeu
- [Prompt 12 — Unreal : interrupteurs et vent de base](prompt-12.md) — Fait — dépend de 05, 07 — essai en jeu
- [Prompt 13 — Unreal : branches et souffle](prompt-13.md) — Fait — dépend de 09, 11, 12 — essai en jeu
- [Prompt 14 — Revue](prompt-14.md) — Fait — dépend de 13
- [Prompt 15 — Finalisation et essai en jeu](prompt-15.md) — À faire — dépend de 14 — essai en jeu
