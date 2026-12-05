# Outils de développement

Index des scripts de `tools/`. Un script réutilisable se range ici et s'ajoute à cet index. Sauf mention contraire, les commandes se lancent depuis la racine du dépôt ; Godot est pris dans `-GodotPath`, sinon `RACINGGAME_GODOT`, sinon `Godot_exe/`.

## Validation du dépôt

- **`verify.ps1`** : validation du dépôt : contrôle de la documentation, compilation, scénarios `RacingGame.Physics.Headless`, puis scripts Godot.
  - `-GodotPath <exe>` (défaut : `RACINGGAME_GODOT`) ; `-HeadlessOnly` saute Godot ; `-ImportAssets` importe d'abord les ressources.
  - `-Client godot|unreal|all` (défaut `godot`) choisit les contrôles client : `unreal` lance `native/publish-host.ps1`, `unreal/build.ps1` et `unreal/test.ps1` (Unreal absent : avertissement, code 0).
  - `-GodotJobs <n>` fixe le nombre de processus Godot simultanés pour les tests sans rendu, lancés avec les enregistrements `--ai-lap` (1 = séquentiel ; 0 ou absent = valeur par défaut `$defaultGodotJobs`).
  - `RG_ONLY` est ignoré (validation toujours complète). « IA : chrono optimal d'Imola » est exclu par `RG_SKIP` (ligne `SKIP` affichée) : la suite headless complète le garde.
  - Les quatre contrôles les plus longs (70 à 90 s : adversaires parallèles, IA mouillée, calibrage réel Cup mouillé, pneus pluie) tournent chacun dans leur processus, à côté des lots qui les excluent (`$heavyChecks`).
  - Un échec n'arrête pas la passe : les étapes et les tests Godot suivants s'exécutent, puis un récapitulatif liste chaque échec (`FAIL  <étape> : <message>`, code 1). Seules les étapes dont dépendent les suivantes arrêtent tout (compilation, import) ; le rejeu est sauté si ses enregistrements échouent.
- **`verify-quick.ps1`** : enveloppe de `verify.ps1`, lancé dans un processus enfant (évite le stderr fatal de PowerShell 5.1). Usage : `./tools/verify-quick.ps1 [-HeadlessOnly] [-ImportAssets] [-Client godot|unreal|all]`.
  - Journal complet dans `artifacts/verification/quick.log` ; n'affiche que les lignes d'erreur et `FAIL`, puis le nombre de contrôles `PASS`, les durées par étape et les 5 lancements Godot les plus longs (lignes `DUREE`, aussi dans `artifacts/verification/durees.txt`).
  - En mode chantier de calibrage, liste les écarts dans `artifacts/verification/ecarts.txt` ([mode chantier](../src/RacingGame.Physics.Headless/README.md)).
- **`rg-only-from-diff.ps1`** : déduit les fragments `RG_ONLY` des fichiers `src/` et `tools/` modifiés (diff contre `-Base main`, indexé et non suivi) d'après la carte `rg-only-map.txt` (première règle qui correspond). Sortie : `aucun`, `complet` ou `frag|frag`. `-Check` vérifie que chaque fragment de la carte existe dans un libellé du banc (code 1 sinon) ; `verify.ps1` l'appelle. Usage : `./tools/rg-only-from-diff.ps1 [-Base main] [-Check]`.
- **`check_docs.py`** : contrôle les .md du dépôt : liens et ancres, chemins et symboles cités entre backticks (contre `src/` et `tools/`), références `fichier:ligne`, titres historiques ; avertissements de longueur (section, ligne) et de marqueurs d'historique. Exceptions commentées dans `check_docs_exceptions.txt`. `python -I tools/check_docs.py [--root <dépôt>]` ; code de retour 1 en cas d'erreur, 2 si le fichier d'exceptions est mal formé. Lancé par `verify.ps1`.
- **`check_plans.py`** : contrôle la structure des plans de `docs/plans/` ([règles](../docs/plans/README.md)) : dossier `NN-<chantier>/` avec index.md, contexte.md et `prompt-NN.md` ; ligne Orchestrateur ; règles communes et prompt de lancement courts ; liste des prompts de l'index (numéros uniques, statuts « À faire » / « Fait », fichiers présents, titres identiques) ; ligne Modèle sous chaque prompt ; contrats liés et cités ; archives sans prompt « À faire ». Un plan en un seul fichier reçoit un avertissement. `python -I tools/check_plans.py` ; code de retour non nul en cas d'erreur.

## Ressources, contenu et export

- **`content/sync-assets.ps1`** : ressources hors de Git (`.glb`, `.bank`, `.hdr`, textures `.png`/`.jpg` de `content/stages/<piste>/` et de son `materials/`, DLL FMOD, `Godot_exe/`), rangées dans `<dépôt>-ressources`, à côté du dépôt principal : relie par liens physiques chacune à sa place. `-Collect` y range d'abord les fichiers nouveaux ou modifiés. À lancer après un clone ou une restauration : depuis le dépôt principal, il installe aussi un hook `post-checkout` qui copie le tout dans chaque nouveau worktree. Worktree existant : `-Target <chemin>`.
- **`content/link-content.ps1`** : relie `content/vehicles`, `content/stages` et `content/surfaces` au projet Godot par des jonctions (`res://vehicles/…` et `res://stages/…` restent valides, les `.import` s'écrivent dans `content/`). Idempotent ; refuse un vrai dossier à la place d'une jonction. Usage : `./tools/content/link-content.ps1 [-Root <arbre de travail>]`.
- **`godot/export-godot.ps1`** : exporte le client Godot (preset « Windows Desktop ») dans `artifacts/export/godot/` (`-Output`, `-GodotPath`) et copie les données de `content/` (`*.json`, `*.bin`, `vehicles/*/audio/*`) dans `<sortie>/content/`, lu par le jeu exporté (`HostPaths.ResolveContentRoot`). Code non nul si un fichier attendu manque ; modèles d'export 4.7.2 .NET absents : message avec la marche à suivre. Profil Godot du launcher pour l'exporté : exécutable `RacingGame.exe`, arguments `--fullscreen -- --session {session} --link {link}` (sans `--path`).

## Véhicules

- **`content/validate_vehicle_schema.py`** : valide les `vehicle.json` d'après `content/vehicles/vehicle.schema.json` (paquet Python `jsonschema` requis) : `python -I tools/content/validate_vehicle_schema.py [vehicle.json ...]`. Sans argument, tous les véhicules. N'affiche que les erreurs.
- **`content/tire_sheet.py` / `content/tire_sheets/`** : génère le fragment du composé (`physics.tires.compound.<essieu>`), les courbes CSV et les chiffres de la fiche JSON ; `--check <vehicle.json> [--axle front|rear]` compare le composé de l'essieu du manifeste. Python standard, sans dépendance.
- **`content/generate_chassis_probes.py`** : échantillonne les points de contact de carrosserie (`chassisGroundProbes`) d'un GLB statique, au format du manifeste (stdout) : `python -I tools/content/generate_chassis_probes.py <glb> --length 4.57 [--max-points 96]`. Nécessite `numpy`.
- **`content/analyze_vehicle_aero.py`** : mesure la surface frontale, les porte-à-faux, la garde au sol et l'aile d'un GLB (JSON) : `python -I tools/content/analyze_vehicle_aero.py <glb> --length 4.57 --wheelbase 2.507` (`--list-nodes` pour les noms). Nécessite `numpy` et `Pillow`.
- **`content/glb_geometry.py`** : bibliothèque de lecture des triangles d'un GLB en repère ISO 8855, utilisée par les deux scripts précédents (pas de commande propre).
- **`content/blender/`** (Blender 5.3) :
  - `prepare_amg_gt3.py` prépare le GLB Sketchfab de la Mercedes-AMG GT3 (orientation, roues, volant, LED, rétroviseurs, essuie-glaces, feux stop) : `blender --background --python tools/content/blender/prepare_amg_gt3.py -- <source.glb> <sortie.glb> [<sortie.blend>]` ;
  - `damage_morphs.py` crée les pièces `dmg_splitter` / `dmg_wing` et les formes `dmg_<zone>` : `blender --background --python tools/content/blender/damage_morphs.py -- <brut.glb> <vehicle.json> <sortie.glb> porsche|mercedes|cup` (la Cup s'applique après `import_ac_car.py`) ;
  - `islands.py` (îlots de triangles, séparation) et `render_check.py` (rendus Workbench de contrôle) sont réutilisables.
- **`content/assetto_corsa/import_ac_car.py`** : import d'une voiture Assetto Corsa ([README](content/assetto_corsa/README.md)).
- **`fmod_bank_inspect/`** : inventaire JSON d'une banque FMOD Studio (événements, paramètres, bus, VCA) : `dotnet build tools/fmod_bank_inspect -c Release --nologo -v q`, puis `fmod_bank_inspect.exe <bank> --master Master.bank --strings Master.strings.bank --out <inventory.json>`. Utilise les DLL de `fmod/`.
- **`godot/capture-car-render.ps1`** : captures de rendu d'une voiture (34 avant, profil, 34 arrière, roue, poursuite, cockpit, puis le relevé GPU) dans `captures/rendu-voiture/<tag>/`. Paramètres : `-Tag`, `-Vehicle <id>` (défaut : la Porsche), `-State propre|sale|pluie|degats` et `-Compare <tag>` pour la planche `<tag>-comparaison.png`. Exige un affichage (pas de headless).
- **`godot/dump_vehicle_materials.gd`** : inventaire des matériaux d'un véhicule (classe, surfaces, chemins de nœuds, albédo, métal, rugosité, transparence, boîte) écrit dans `materiaux-<id>.txt`. Usage : `godot --path src/clients/RacingGame.Client.Godot --script tools/godot/dump_vehicle_materials.gd -- --vehicle <id> --out <dossier>`.
- **`godot/bake_vehicle_ao.gd`** : cuit l'occlusion ambiante d'une voiture dans `vehicles/<id>/ao.res`. Usage : `godot --path src/clients/RacingGame.Client.Godot --script tools/godot/bake_vehicle_ao.gd -- --vehicle <id>`. À relancer pour toute nouvelle voiture (voir `content/vehicles/README.md`, section matériaux et occlusion).

## Circuits

- **`content/assetto_corsa/import-ac-track.ps1`** : convertit un mod de circuit Assetto Corsa en package complet (commande unique). Procédure : [guide d'import](../docs/import-circuit-assetto-corsa.md) ; scripts : [README](content/assetto_corsa/README.md).
- **Carte de gomme de référence** : `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --build-rubber-map --stages content/stages --stage <id> [--car-laps 600] [--spread 0.35] [--seed 1]` produit `rubber.bin` et calibre le bloc `rubber` de `stage.json`.
- **Carte de drainage** : `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --build-drainage-map --stages content/stages --stage <id>` échantillonne le terrain, remplit les cuvettes, écrit `water.bin` (RWB1) et le bloc `water` de `stage.json`, puis n'affiche que taille, durée, cuvettes > 2 mm, capacités p50/p95/max et dévers médian.
- **`content/bake-road-uv.ps1`** : cuit `TEXCOORD_1` (station, décalage de route) dans le GLB d'un circuit : repères, cuisson, rangement, réimport Godot. `./tools/content/bake-road-uv.ps1 -Stage <id> [-SkipGodot] [-Store]` ; `-Store` range aussi le GLB cuit dans `<dépôt>-ressources`. Bibliothèque et tests : [road_uv](content/road_uv/README.md).
- **`godot/bake-far-height.ps1`** : cuit `stages/<id>/far_height.bin`, le champ de hauteur des ombres lointaines (`bake_far_height.gd`). `./tools/godot/bake-far-height.ps1 -Stage imola_2024|sebring|daytona|long_beach [-SkipBuild]` ; aperçu dans `artifacts/far-height/<id>.png`. Exige un affichage.
- **`content/blender/vegetation/`** : arbres 3D générés par scripts Blender (essences, LOD, imposteurs) : [README](content/blender/vegetation/README.md).
- **`godot/capture-track-render.ps1`** : captures de rendu de la piste (`capture_track_render.gd`, vues de `capture_track_views.json`) dans `captures/rendu-piste/`. Paramètres : `-Tag` (obligatoire), `-Stage imola_2024|sebring|daytona|long_beach|tous`, `-State sec|mouille|tous`, `-Quality Bas|Moyen|Haut|Ultra` (défaut `Haut`), `-Debug <mode>`, `-Compare <tag>` pour la planche `<tag>-comparaison.png`. Exige un affichage.
- **`godot/probe_stage_visual.gd`** : sonde le visuel d'une spéciale importé par Godot (nombre de maillages, surfaces texturées, emprise, matériaux à textures répétées). Usage : `godot --headless --path src/clients/RacingGame.Client.Godot --script <chemin absolu du script> -- res://stages/<id>/<fichier>.glb` ; le GLB doit déjà être importé.

## Calibrage et mesures

- **`content/surfaces/calibrate_offtrack.py`** : lance le scénario headless de décélération et d'enfoncement hors piste de la Porsche 992, puis imprime le tableau mesures/cibles. `python -I tools/content/surfaces/calibrate_offtrack.py [--vehicles dossier]`. Les cases « à calibrer » requièrent une cible définie avant réglage.
- **`godot/perf-ablation.ps1`** : mesure le coût de chaque poste de rendu (`perf_ablation.gd`).
  - Porsche au départ, plein écran, sans synchro verticale, dossier utilisateur isolé ; référence en vue de poursuite et cockpit, puis un poste coupé ou allégé à la fois (rétroviseurs, sonde de carrosserie, FSR2, ombres, SSAO, SSIL, SSR, brouillard, ciel, compositeur, herbe, arbres, interface).
  - Paramètres : `-Stage <id>`, `-State sec|mouille`, `-Quality <q>`, `-Baseline` (références seules), `-Only <a|b>` (essais dont le libellé contient un fragment), `-NoBuild`.
  - Exige un affichage, une machine au repos (aucune autre instance du jeu) et aucune touche pendant le passage (Maj+Échap ferme le jeu, un changement de vue fausse la suite ; la ligne « base vue cockpit (fin) » doit retrouver la référence). Rapport et journal dans `artifacts/perf-ablation/`.
- **`godot/measure_windscreen_gpu.gd`** : mesure le surcoût GPU du rendu de pare-brise simulé : Porsche, vue intérieure, pluie I 60 ; sans calque, calque analytique, puis carte de hauteur `WindscreenDrops` + `WindscreenGlass` pour N gouttes × TexW. Avec affichage, sur le modèle de `verify.ps1` (`Invoke-GodotTest`) : `--script tools/godot/measure_windscreen_gpu.gd -- --windscreen-gpu <userdata contenant /windscreen-gpu-test/>` ; écrit `artifacts/pluie-simulee/gpu.txt` et des captures.

## Client natif et Unreal

- **`tools/native/`** : publication NativeAOT de `RacingGame.Host.Native` (`publish-host.ps1`), banc C++ et empreinte AOT (`run-bench.ps1`, `build-bench.ps1`, `find-msvc.ps1`). [README](native/README.md)
- **`tools/unreal/`** : projet `src/clients/RacingGame.Client.Unreal/` : import du contenu (`import-content.ps1`), build (`build.ps1`) et tests (`test.ps1`), Unreal localisé par `find-unreal.ps1`.

## Scénarios Godot

Scripts `godot/verify_*.gd`, lancés par `verify.ps1` (sauf `verify_water_film.gd`, à lancer à la main avec affichage). `verify_vehicle.gd` est l'aide partagée (analyse de `--vehicle`, lecture du manifeste, dossier utilisateur isolé, démarrage de la scène de jeu).

**Par véhicule.** `verify_wiper`, `verify_dashboard_display`, `verify_dashboard_leds`, `verify_tire_deformation`, `verify_center_mirror`, `verify_fuel_menu` et `verify_free_camera` acceptent `--vehicle <id>` en dernier argument (défaut : la Porsche, `2024_porsche_992_gt3_r`). `verify.ps1` les lance une fois par package de `content/vehicles` (la Porsche d'abord, puis les autres dans un sous-dossier `<test>/<id>`). Les attentes propres à une voiture (gabarit et pages de l'écran, capacité du curseur d'essence) sont des tables `EXPECTED*` en tête des scripts, à compléter pour une nouvelle voiture ; les noms de nœuds viennent du `vehicle.json`. La barre de régime d'une voiture autre que la Porsche est contrôlée d'après `dashboardLights.segmentBar` du manifeste.

- `verify_wiper.gd` : essuie-glaces, harnais, filet de vitre et peluche (arguments : `--wiper` et dossier utilisateur isolé).
  - Nombre de balais comparé à `visual.wipers` ; balai passif sous le vent et les accélérations.
  - Moteur : `Off` immobile, `Low` balaie l'amplitude de `visual.wipers` dans la vitre, retour au repos en `Off`, un balayage depuis `Off`.
  - Géométrie, si `visual.nodes.windshield` est déclaré : tant que le balai est au-dessus de la vitre, son écart au verre varie de moins de 7,5 % de sa longueur, et la zone essuyée sous la pluie part à moins de 15° de la pointe du balai.
- `verify_center_mirror.gd` : rétroviseur central (type `mirror` ou `camera` attendu, maillages de rétroviseur résolus, rendu actif en vue intérieure ; arguments : `--center-mirror`, dossier utilisateur isolé, type attendu, et en option un `.png` de capture en fenêtre réelle, par ex. dans `artifacts/center-mirror/`).
- `verify_tire_deformation.gd` : déformation visuelle des pneus (noms lus dans `visual.tireDeformation.tireMeshes` ; shader sur les pneus seuls, géométrie mesurée, uniformes locaux, bas local qui tourne avec la roue, forme transmise au HUD identique à celle du pneu 3D, retour aux matériaux d'origine).
- `verify_free_camera.gd` : caméra libre (entrée sans saut, orbite à 180°, jamais sous la piste, repère voiture stable, sortie, souris libérée).
- `verify_dashboard_display.gd` : écran du tableau de bord (écran résolu, pages parcourues, commandes de cockpit transmises au solveur).
- `verify_dashboard_leds.gd` : LED du tableau de bord (matériaux distincts, émission qui suit les signaux forcés, barre de régime, clignotement au limiteur, extinction contact coupé).
- `verify_fuel_menu.gd` : essence au départ (argument `--fuel-menu`, dossier utilisateur isolé).

**Par circuit et rendu.**

- `verify_imola_stage.gd` : chargement et départ à Imola (`--imola` ou `--porsche`, dossier utilisateur isolé).
- `verify_stage_replay.gd` : mode rejeu du client sur des replays que `verify.ps1` fait produire au headless dans `artifacts/verification/<run>/replays/` (refus sans crash, véhicule et circuit de l'en-tête, avancée sur l'axe, pause, reprise, vitesses, redémarrage, avertissement, fin ; arguments : `--stage-replay`, dossier utilisateur isolé, trois `.rgreplay`).
- `verify_stage_materials.gd` : shaders Assetto Corsa des circuits (`AcMultilayer.gdshader` se compile avec ses uniformes ; chaque `stages/*/materials.json` ne référence que des textures existantes et des paramètres cohérents).
- `verify_vegetation.gd` : arbres 3D de Sebring (`VegetationField` présent, autant d'arbres que `vegetation.json`, aucune surface des matériaux remplacés visible, aucune couronne dans le couloir de l'axe).
- `verify_tire_emissions.gd` : rendu des émissions de pneus (quatre roues équipées ; compteurs injectés par l'API de vérification : rien à l'arrêt ni en roulage sec, fumée à l'avant seulement pendant un blocage, rien à la première image après un reset ; arguments : `--tire-emissions` et dossier utilisateur isolé).
- Avec affichage, pour leurs captures : `verify_rubber_overlay.gd` (gomme sur la piste), `verify_skidmarks.gd` (traces de pneus), `verify_wet_track.gd` (piste sèche, I 30 et I 100 ; vues virage, ligne droite, flaque), `verify_rain_render.gd` (pluie et pare-brise : particules proportionnelles à l'intensité, gouttes de la carte de hauteur égales aux gouttes simulées, secteurs balayés plus secs, surcoût GPU du calque d'au plus 1,0 ms ; captures dans `artifacts/pluie/`).
- `verify_water_film.gd` : film d'eau sur la carrosserie (`WaterFilmStep.gdshader` : film non nul après la pluie, dérive vers l'avant au freinage et latérale en virage, bornes [0, 1] ; capture `artifacts/gouttes-carrosserie/film.png`). Exige un rendu GPU.
