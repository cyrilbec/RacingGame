# Outils de développement

Carte de gomme de référence : `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --build-rubber-map --stages src/RacingGame.Client/stages --stage <id> [--car-laps 600] [--spread 0.35] [--seed 1]` produit `rubber.bin` et calibre le bloc `rubber` de `stage.json`.

Carte de drainage : `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --build-drainage-map --stages src/RacingGame.Client/stages --stage <id>` échantillonne le terrain, remplit les cuvettes, écrit `water.bin` (RWB1) et le bloc `water` de `stage.json`, puis n'affiche que taille, durée, cuvettes > 2 mm, capacités p50/p95/max et dévers médian.

## Validation du dépôt

- **`verify.ps1`** : Validation du dépôt : compilation, scénarios `RacingGame.Physics.Headless`, puis scripts Godot (`-GodotPath`). `-HeadlessOnly` saute Godot. `-GodotJobs <n>` fixe le nombre de processus Godot simultanés pour les tests sans rendu, lancés avec les enregistrements `--ai-lap` (1 = séquentiel ; 0 ou absent = valeur par défaut `$defaultGodotJobs`).
- **`verify-quick.ps1`** : Enveloppe de `verify.ps1` : lance la validation dans un processus enfant (évite le stderr fatal de PowerShell 5.1), journal complet dans `artifacts/verification/quick.log`, n'affiche que les lignes erreur et FAIL, puis le nombre de contrôles PASS, les durées par étape et les 5 lancements Godot les plus longs (lignes `DUREE` écrites dans `artifacts/verification/durees.txt`). `verify.ps1` ignore `RG_ONLY` (validation toujours complète). Godot est pris dans `-GodotPath`, sinon `RACINGGAME_GODOT`, sinon `Godot_exe/`. Usage : `./tools/verify-quick.ps1 [-HeadlessOnly] [-ImportAssets]`.
- **`headless-catalogue.ps1`** : Génère `src/RacingGame.Physics.Headless/CATALOGUE.md` (libellés de la suite et de chaque spéciale livrée) en lançant le banc avec `RG_LIST=1`, sans exécuter les contrôles. `-Check` échoue si le fichier est périmé ; `-NoBuild` saute la compilation. `verify.ps1` appelle `-Check -NoBuild`. Usage : `./tools/headless-catalogue.ps1 [-Check] [-NoBuild]`.
- **`rg-only-from-diff.ps1`** : Déduit les fragments `RG_ONLY` des fichiers `src/` et `tools/` modifiés (diff contre `-Base main`, indexé et non suivi) d'après la carte `rg-only-map.txt` (première règle qui correspond). Sortie : `aucun`, `complet` ou `frag|frag`. `-Check` vérifie que chaque fragment de la carte existe dans un libellé du banc (code 1 sinon) ; `verify.ps1` l'appelle après l'étape `catalogue`. Usage : `./tools/rg-only-from-diff.ps1 [-Base main] [-Check]`.
- **`sync-assets.ps1`** : Ressources hors de Git (`.glb`, `.bank`, `.hdr`, DLL FMOD, `Godot_exe/`), rangées dans `<dépôt>-ressources`, à côté du dépôt principal : relie par liens physiques chacune à sa place. `-Collect` y range d'abord les fichiers nouveaux ou modifiés. À lancer après un clone ou une restauration : depuis le dépôt principal, il installe aussi un hook `post-checkout` qui copie le tout dans chaque nouveau worktree. Worktree existant : `-Target <chemin>`.

## Données et véhicules

- **`validate_vehicle_schema.py`** : Valide les `vehicle.json` d'après `src/RacingGame.Client/vehicles/vehicle.schema.json` (paquet Python `jsonschema` requis) : `python -I tools/validate_vehicle_schema.py [vehicle.json ...]`. Sans argument, tous les véhicules. N'affiche que les erreurs.
- **`tire_sheet.py` / `tire_sheets/`**
  - *Rôle* : Génère le fragment du composé (`physics.tires.compound.<essieu>`, ancien format : `physics.surfaces.tarmacDry`), les courbes CSV et les chiffres de la fiche JSON ; `--check <vehicle.json> [--axle front
  - rear]` compare le composé de l’essieu du manifeste. Utilise Python standard, sans dépendance.
- **`assetto_corsa/import-ac-track.ps1`** : Convertit un mod de circuit Assetto Corsa en package complet (commande unique). Procédure : [guide d’import](../docs/import-circuit-assetto-corsa.md).
- **`capture-car-render.ps1`** : captures de rendu d'une voiture (34 avant, profil, 34 arrière, roue, poursuite, cockpit, puis le relevé GPU) dans `captures/rendu-voiture/<tag>/`. Paramètres : `-Tag`, `-Vehicle <id>` (défaut : la Porsche), `-State propre|sale|pluie|degats` et `-Compare <tag>` pour la planche `<tag>-comparaison.png`. Exige un affichage (pas de headless). Godot : `RACINGGAME_GODOT` ou le chemin par défaut.
- **`dump_vehicle_materials.gd`** : inventaire des matériaux d'un véhicule (classe, surfaces, chemins de nœuds, albédo, métal, rugosité, transparence, boîte) écrit dans `materiaux-<id>.txt`. Usage : `godot --path src/RacingGame.Client --script tools/dump_vehicle_materials.gd -- --vehicle <id> --out <dossier>`.
- **`bake_vehicle_ao.gd`** : cuit l'occlusion ambiante d'une voiture dans `vehicles/<id>/ao.res`. Usage : `godot --path src/RacingGame.Client --script tools/bake_vehicle_ao.gd -- --vehicle <id>`. À relancer pour toute nouvelle voiture (voir `src/RacingGame.Client/vehicles/README.md`, section matériaux et occlusion).

## Calibrage et mesures

- **`surfaces/calibrate_offtrack.py`** : Lance le scénario headless de décélération et d’enfoncement hors piste de la Porsche 992, puis imprime le tableau mesures/cibles. `python -I tools/surfaces/calibrate_offtrack.py [--vehicles dossier]`. Les cases « à calibrer » requièrent une cible définie avant réglage.
- **`measure_windscreen_gpu.gd`** : Mesure le surcoût GPU du rendu de pare-brise simulé (plan 21) : Porsche, vue intérieure, pluie I 60 ; calque retiré, calque analytique, puis carte de hauteur `WindscreenDrops` + `WindscreenGlass` pour N gouttes × TexW. Avec affichage, sur le modèle de `verify.ps1` (`Invoke-GodotTest`) : `--script tools/measure_windscreen_gpu.gd -- --windscreen-gpu <userdata contenant /windscreen-gpu-test/>` ; écrit `artifacts/pluie-simulee/gpu.txt` et des captures.

## Contrôle des docs et plans

- **`check_plans.py`** : Contrôle la structure des plans de `docs/plans/` : dossier `NN-<chantier>/` avec index.md, contexte.md et `prompt-NN.md` ; ligne Orchestrateur ; règles communes et prompt de lancement courts ; liste des prompts de l'index (numéros uniques, statuts « À faire » / « Fait », fichiers présents, titres identiques) ; ligne Modèle sous chaque prompt ; archives sans prompt « À faire ». L'ancien format en un seul fichier reçoit un avertissement : `python -I tools/check_plans.py`. Code de retour non nul en cas d'erreur.
- **`check_docs.py`** : Contrôle les .md du dépôt : liens et ancres, chemins et symboles cités entre backticks (contre `src/` et `tools/`), références `fichier:ligne`, titres historiques ; avertissements de longueur (section, ligne) et de marqueurs d'historique. Exceptions commentées dans `check_docs_exceptions.txt`. `python -I tools/check_docs.py [--root <dépôt>]` ; code de retour 1 en cas d'erreur, 2 si le fichier d'exceptions est mal formé.
- **`assetto_corsa/`** : Importeur de circuits et de spéciales Assetto Corsa ([README](assetto_corsa/README.md)).
- **`generate_chassis_probes.py`** : Échantillonne les points de contact de carrosserie (`chassisGroundProbes`) d'un GLB statique, au format du manifeste (stdout) : `python -I tools/generate_chassis_probes.py <glb> --length 4.57 [--max-points 96]`. Nécessite `numpy`.
- **`analyze_vehicle_aero.py`** : Mesure la surface frontale, les porte-à-faux, la garde au sol et l'aile d'un GLB (JSON) : `python -I tools/analyze_vehicle_aero.py <glb> --length 4.57 --wheelbase 2.507` (`--list-nodes` pour les noms). Nécessite `numpy` et `Pillow`.
- **`glb_geometry.py`** : Bibliothèque de lecture des triangles d'un GLB en repère ISO 8855, utilisée par les deux scripts précédents (pas de commande propre).
- **`blender/`** : Préparation de GLB Sketchfab dans Blender : `blender --background --python tools/blender/prepare_amg_gt3.py -- <source.glb> <sortie.glb> [<sortie.blend>]` (Mercedes-AMG GT3 : orientation, roues, volant, LED, rétroviseurs, essuie-glaces, feux stop) ; `damage_morphs.py` (pièces `dmg_splitter`/`dmg_wing` et formes `dmg_<zone>`, plan 14 ; 4e argument `porsche`, `mercedes` ou `cup` : la Cup s'applique après `import_ac_car.py`, `blender --background --python tools/blender/damage_morphs.py -- <brut.glb> <vehicle.json> <sortie.glb> cup`) ; `islands.py` (îlots de triangles, séparation) et `render_check.py` (rendus Workbench de contrôle) sont réutilisables. Blender 5.3.
- **`fmod_bank_inspect/`** : Inventaire JSON d'une banque FMOD Studio (événements, paramètres, bus, VCA) : `dotnet build tools/fmod_bank_inspect -c Release --nologo -v q`, puis `fmod_bank_inspect.exe <bank> --master Master.bank --strings Master.strings.bank --out <inventory.json>`. Utilise les DLL de `fmod/`.

## Client natif et Unreal

- **`tools/native/`** : publication NativeAOT de `RacingGame.Host.Native` (`publish-host.ps1`), banc C++ et empreinte AOT (`run-bench.ps1`, `build-bench.ps1`, `find-msvc.ps1`).
- **`tools/unreal/`** : projet `src/RacingGame.Unreal/` : import du contenu (`import-content.ps1`), build (`build.ps1`) et tests (`test.ps1`), Unreal localisé par `find-unreal.ps1`.

## Scénarios Godot

- **`verify_*.gd`**
  - Scénarios Godot lancés par `verify.ps1`. `verify_wiper`, `verify_dashboard_display`, `verify_dashboard_leds`, `verify_tire_deformation`, `verify_center_mirror`, `verify_fuel_menu` et `verify_free_camera` acceptent `--vehicle <id>` en dernier argument (défaut : la Porsche, `2024_porsche_992_gt3_r`)
  - `verify.ps1` les lance une fois par package de `src/RacingGame.Client/vehicles` (la Porsche d'abord, puis les autres dans un sous-dossier `<test>/<id>`). Les attentes propres à une voiture (gabarit et pages de l'écran, capacité du curseur d'essence) sont des tables `EXPECTED*` en tête des scripts, à compléter pour une nouvelle voiture
  - les noms de nœuds viennent du `vehicle.json`.
  - `verify_vehicle.gd` est l'aide partagée (analyse de `--vehicle`, lecture du manifeste, index dans le sélecteur).
  - La barre de régime d'une voiture autre que la Porsche est contrôlée d'après `dashboardLights.segmentBar` du manifeste.
  - `verify_stage_replay.gd` couvre le mode rejeu du client sur des replays que `verify.ps1` fait produire au headless dans `artifacts/verification/<run>/replays/` (refus sans crash, véhicule et circuit de l'en-tête, avancée sur l'axe, pause, reprise, vitesses, redémarrage, avertissement, fin ; arguments : `--stage-replay`, dossier utilisateur isolé, trois `.rgreplay`).
  - `verify_free_camera.gd` couvre la caméra libre (entrée sans saut, orbite à 180°, jamais sous la piste, repère voiture stable, sortie, souris libérée).
  - `verify_center_mirror.gd` couvre le rétroviseur central (type `mirror` ou `camera` attendu, maillages de rétroviseur résolus, rendu actif en vue intérieure ; arguments : `--center-mirror`, dossier utilisateur isolé, type attendu, et en option un `.png` de capture en fenêtre réelle, par ex. dans `artifacts/center-mirror/`).
  - `verify_wiper.gd` couvre les essuie-glaces, le harnais, le filet de vitre et la peluche (nombre de balais comparé à `visual.wipers` ; balai passif sous le vent et les accélérations ; moteur : `Off` immobile, `Low` balaie l’amplitude de `visual.wipers` dans la vitre, retour au repos en `Off`, un balayage depuis `Off` ; arguments : `--wiper` et dossier utilisateur isolé).
  - `verify_tire_emissions.gd` couvre le rendu des émissions de pneus (quatre roues équipées ; compteurs injectés par l'API de vérification : rien à l'arrêt ni en roulage sec, fumée à l'avant seulement pendant un blocage, rien à la première image après un reset ; arguments : `--tire-emissions` et dossier utilisateur isolé).
  - `verify_tire_deformation.gd` couvre la déformation visuelle des pneus (noms lus dans `visual.tireDeformation.tireMeshes` ; shader sur les pneus seuls, géométrie mesurée, uniformes locaux, bas local qui tourne avec la roue, forme transmise au HUD identique à celle du pneu 3D, retour aux matériaux d'origine).
