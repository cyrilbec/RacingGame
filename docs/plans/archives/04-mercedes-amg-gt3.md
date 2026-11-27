# Chantier « Mercedes-AMG GT3 Evo » — plan par lots

Intégrer la Mercedes-AMG GT3 Evo (livrée Red Bull) comme deuxième voiture, **avec toutes les fonctionnalités de la Porsche 992 GT3 R**, uniquement par les données du paquet (`vehicle.json`, `model.tscn`, GLB, banques), sans classe C# propre à la voiture. Les fonctions génériques manquantes se corrigent dans le code commun, jamais par un cas particulier « Mercedes ».

Chaque lot est un prompt autonome : l'orchestrateur copie la section du lot, avec « Règles communes », « Faits établis » et « Contrats figés », dans le prompt de l'agent.

## Prompt de lancement (à coller dans une nouvelle session)

> Tu orchestres le chantier décrit dans `docs/plans/04-mercedes-amg-gt3.md`. Lis ce plan en entier, puis `CLAUDE.md` et `AGENTS.md`. Pose d'abord à l'utilisateur, en une seule fois, les questions de la section « Décisions à prendre avant de lancer ». Exécute ensuite M0 toi-même, puis lance les vagues dans l'ordre : sous-agents au modèle indiqué, lots d'une même vague en parallèle dans leur worktree (`isolation: "worktree"`), fusion dans `feature/mercedes-amg-gt3` entre deux vagues. Ne lance la validation Godot complète qu'une fois, dans M8. Un lot qui échoue deux fois sur le même point s'arrête et rend compte ; relance un lot haiku avec sonnet. À la fin, compte rendu bref : fichiers modifiés, contrôles exécutés, échecs, essais restant à faire en jeu (FFB sur Moza R12, son, visuels).

## Décisions à prendre avant de lancer

| # | Question | Recommandation |
|---|---|---|
| D1 | Identifiant du paquet : garder le dossier suivi `vehicles/mercedes_amg_gt3/` ou le renommer `2024_mercedes_amg_gt3_evo` (convention de la Porsche) ? | Renommer avec `git mv` dans M0 (le `.glb.import` est régénéré par Godot). |
| D2 | `rss_gtm_mercer_v8.bank` pèse 170 Mo (au-delà des 100 Mo acceptés par GitHub ; aucun dépôt distant aujourd'hui). Versionner tel quel, passer à Git LFS pour `*.bank`/`*.glb`, ou laisser la banque hors Git ? | Versionner tel quel tant qu'il n'y a pas de dépôt distant ; noter la limite dans `SPECIFICATIONS.md`. |
| D3 | Écran du tableau de bord : gabarit `generic` existant, ou nouveau gabarit `amg` dérivé de `DashboardScreen` imitant l'écran Bosch de l'AMG ? | `generic` d'abord ; `amg` en lot optionnel M5b. |
| D4 | Branche de départ : `feature/mercedes-amg-gt3` depuis `main` après fusion de `feature/abs-ffb-plus-fort`, ou depuis la branche courante ? | Depuis `main` après fusion. |

## Faits établis (relevés le 2026-11-26)

### GLB `vehicles/mercedes_amg_gt3/mercedes_benz_amg_gt3_red_bull.glb` (55 Mo)

- Export Sketchfab **brut**, non préparé : 179 nœuds anonymes (`Object_N`), **57 maillages fusionnés par matériau**, 34 matériaux (préfixe `MI_Mercedes_AMG_GT3_Evo_`), 41 textures intégrées. Aucun groupe `Wheel*`, aucun nœud nommé.
- Repère du maillage brut : Z en haut, Y latéral, **avant vers +X** (phares à x ≈ +1,7…+2,1 ; feux arrière à x ≈ −2,2…−1,7, z 0,65–0,85). Une chaîne de matrices Sketchfab (rotations ±90° autour de X) est posée sur les nœuds racines. À réorienter vers `-Z` avant, `+Y` haut, sans matrice parasite.
- Emprise brute : longueur ≈ 4,65 m, largeur ≈ 2,06 m, hauteur ≈ 1,24 m (déjà en mètres). Volant et siège côté +Y brut, c.-à-d. **conduite à gauche**.
- Maillages utiles (indice : matériau, triangles, emprise brute) :
  - `52 Tyre_Inst` (7 392) : **les quatre pneus dans un seul maillage**.
  - `44–47 Rim_Inst` (≈ 12 500 chacun) : jantes regroupées de façon irrégulière (un maillage couvre parfois deux roues ou deux essieux). Essieu avant x ≈ +1,40, arrière x ≈ −1,23 ⇒ empattement ≈ 2,63 m.
  - `12 Brake_Disc_Inst`, `13–14 Caliper_Inst` : disques et étriers, quatre roues mélangées.
  - `11 CF_Steering_Wheel`, `48–49 Steering_Wheel_Inst` : volant (x −0,17…−0,01, y 0,23…0,56, z 0,62…0,80).
  - `2 Cockpit_Screen` (138) : écran du tableau de bord ; `3 Interactive_Lights` (220) juste à côté : **LED** (shift lights, voyants) à découper une par une.
  - `4 Net_Share` (3 264), `5 stitches_Share` : filet de vitre, probablement avec les sangles du harnais ; à séparer.
  - `53 windows_Glass_Inst` : toutes les vitres ensemble (pare-brise à isoler) ; `54 Windows_Stickers`.
  - `56 WorldGridMaterial` (174, matériau par défaut d'Unreal) : **les glaces des trois rétroviseurs** (portières à y ≈ ±1,0 ; central = îlot de 44 triangles, x ≈ 0,06, y ±0,11, z 1,02–1,08, ≈ 22 × 6 cm). À séparer en trois maillages avec un matériau de glace propre.
  - **Rétroviseur central** (présent, confirmé par l'utilisateur) : glace ci-dessus ; boîtier = îlot de 938 triangles de `29 Interior_Details` (x 0,06–0,12, y ±0,11, z 1,01–1,10). C'est un vrai rétroviseur : `centerMirrorMode` `"mirror"`.
  - **Essuie-glaces : deux balais** (présents, confirmés par l'utilisateur), fusionnés dans `31 Interior_Details` (2 920 triangles, x 0,28–0,72, z 0,71–0,85, au pied du pare-brise qui s'arrête à x ≈ 0,6, z ≈ 0,79). Balais probables : deux îlots identiques de 872 triangles, l'un le long de la base (x 0,53–0,59, y −0,13…+0,38), l'autre en biais (x 0,28–0,57, y −0,75…−0,32) ; bras et pivots probables : îlots de 144 et 184 triangles (x ≈ 0,48–0,68, y ≈ −0,52…−0,27 et +0,17…+0,69). À confirmer visuellement dans Blender, avec les autres îlots du maillage 31.
  - `35–37 Lights`, `38 Lights_Glass_Inst` : optiques avant/arrière ; isoler les feux stop dans un matériau `BrakeLamps`.
  - Non identifié : second écran (chrono). S'il n'existe pas, M5 ajoute un quad dans `model.tscn`.
- Relevés par îlots de triangles (sommets de même position fusionnés) : `artifacts/mercedes-amg-gt3/islands.txt` (local). `tools/glb_geometry.py` lit déjà les triangles en repère ISO 8855 ; le script d'îlots peut y être ajouté par M1.

### Son `sound/Mercedes AMG GT3/` (non suivi par Git)

- `rss_gtm_mercer_v8.bank` (170 Mo) et `GUIDs.txt`. **Pas de `Master.bank` ni `Master.strings.bank`.**
- Même version de format FMOD que la banque Porsche (`FMT` 80/70), mêmes noms de paramètres (`rpms`, `throttle`, `state`, `speed`, `drivetrain_speed`, `decay`, `boost`, `turbo`).
- **Les 29 GUID de bus, VCA et instantanés sont identiques** à ceux de la Porsche : réutiliser les `Master.bank` et `Master.strings.bank` de `vehicles/2024_porsche_992_gt3_r/audio/` (copie dans le paquet Mercedes ; un chemin `..` est refusé).
- Correspondance des rôles `studioEvents` (d'après `GUIDs.txt`) :

  | Rôle | Événement | GUID |
  |---|---|---|
  | `engineExt` | `engine_ext` | `{29cb5182-5101-47e7-8e13-665f95ba6c4b}` |
  | `engineInt` | `engine_int` | `{ef8aa8dd-1c82-4bd3-94da-b997ad824849}` |
  | `limiter` | `limiter` | `{fc0141c4-5c1a-4c6c-a5d8-9d9b7050df53}` |
  | `gearExt` | `gear_ext` | `{72eff552-8c14-4f94-b1fa-09706df73254}` |
  | `gearInt` | `gear_int` | `{f05f5184-1081-460c-9759-052fe00372fd}` |
  | `backfireExt` | `backfire_ext` | `{6103e069-4424-4e2a-8a72-f677aec29b49}` |
  | `backfireInt` | `backfire_int` | `{e9ec621d-7797-4f12-8f25-787cc3889921}` |
  | `transmission` | `transmission` | `{a3f59ec6-5189-40b4-8053-53859dfede99}` |
  | `skidExt` | `skid_ext` | `{23a05cde-189b-4037-813c-2da36892e7bd}` |
  | `skidInt` | `skid_int` | `{f147e4bb-387d-4a6e-95dc-ab4bb9081f4e}` |
  | `wind` | `wind` | `{4ebb5f4a-e52b-43d9-ba6d-837071bc7571}` |

  Les autres événements (`turbo`, `tractioncontrol_*`, `gear_grind`, `horn`, `door`, `wheel`, `bodywork`) ne sont pas branchés, comme pour la Porsche. Le V8 atmosphérique n'a pas de turbo : pas de `physics.engine.turbo`.

### Fonctionnalités de la Porsche à reproduire (liste de contrôle)

Référence : `vehicles/2024_porsche_992_gt3_r/vehicle.json`, `model.tscn`, `SPECIFICATIONS.md`, et `vehicles/README.md` (procédure complète, à suivre).

- **Modèle** : quatre groupes de roue `Wheel*` avec étriers `Wheel*Caliper` (braquage + roulement), pneus séparés pour `visual.tireDeformation`, volant animé (`SteeringWheel`, `steering_wheel_group_path`), `DriverEye`, `BrakeLamps` + `BrakeLightLeft/Right`, `HeadlightLeft/Right`, `Exhaust`.
- **Habitacle** : `visual.nodes` (`harness`, `windowNet`, `centerMirror`, `windshield`, `sideMirrors`), `visual.centerMirrorMode` + `centerMirrorYawDegrees/PitchDegrees`, `visual.cabinLighting`, `visual.keychain` (peluche capybara, marqueur `Keychain`), `visual.wipers` (Porsche : un balai ; Mercedes : deux, marqueurs `WiperPivot`, `WiperPivot2`, `WiperMotor`).
- **Physique** : `drivetrain`, `massComponents` (dont `driver` 80 kg et `fuel` demi-plein), géométrie, `steering` (indices FFB), `aerodynamics` (carte aéro), freins, `pitLimiter`, `fuel`, `engineThermal`, `upshift`, `driverAids` (ABS, TC), `cockpit` (ABS, TC, répartition, cartographie de pédale, cartographies moteur), `chassisGroundProbes`, `chassisCollisionSpheres`, `engine` (courbe, dynamique, fluctuation au ralenti, rupteur), `gearbox` (dynamique de passage, embrayage), `differentials`, `suspension` par essieu, `tires` (modèles avant/arrière thermiques et usure), `surfaces`.
- **Audio** : banque Studio + Master banks, `studioEvents`, `studioCabinVibrationGain`, `cabinVibration`, `wipers`.
- **Tableau de bord** : `dashboardDisplay`, `lapTimerDisplay`, `dashboardLights` (barre de régime, voyants ABS/TC/limiteur/carburant…).

## Règles communes (à inclure dans chaque prompt)

- Lire `CLAUDE.md` et `AGENTS.md` à la racine : ils font foi (périmètre de lecture, économie de tokens, documentation obligatoire, validation).
- Ne pas parcourir le dépôt : partir des fichiers cités dans le lot, chercher avec grep avant d'ouvrir, lire `vehicles/README.md` par sections. Ne jamais ouvrir un `.glb`, `.bank` ou `.blend` comme texte.
- Aucune classe ni branche de code propre à la Mercedes. Si une fonction générique bloque (chemin en dur, hypothèse « Porsche »), la généraliser dans le code commun et ajouter un scénario.
- Ne modifier que les blocs du manifeste attribués au lot (voir « Contrats figés »), pour que les fusions restent sans conflit.
- Valeurs réelles sourcées (constructeur, SRO, presse spécialisée) ; toute estimation ou reprise de la Porsche est marquée comme telle dans `SPECIFICATIONS.md`.
- Itérer avec `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --check-vehicle <id>`, `python -I tools/validate_vehicle_schema.py` et `./tools/verify.ps1 -HeadlessOnly` (sortie filtrée `error|FAIL|PASS`). Godot seulement là où le lot le dit (exécutable : `./Godot_exe/Godot_v4.7.2-stable_mono_win64_console.exe`, import : `--headless --path src/RacingGame.Client --editor --import`).
- Ne pas affaiblir les assertions ni les seuils existants de la Porsche.
- Artefacts de diagnostic dans `artifacts/mercedes-amg-gt3/` ; ne rapporter que les chiffres clés.
- Documentation par sections ciblées dans le même lot ; nouveau paramètre : rôle, unité, défaut.
- Commit en fin de lot sur la branche du worktree, chemins explicites, message en français.
- Compte rendu final en moins de 15 lignes : fichiers modifiés, contrôles exécutés et résultats, points ouverts. Pas de code recopié.

## Contrats figés

`<id>` désigne l'identifiant choisi en D1 ; `<pkg>` = `src/RacingGame.Client/vehicles/<id>/`.

| Fichier ou bloc | Propriétaire | Autres lots |
|---|---|---|
| GLB, `.glb.import`, `tools/blender/*` | M1 | lecture seule |
| `model.tscn` | M1 (création), M4 (marqueurs d'habitacle) | M5 n'ajoute que le nœud du chrono s'il est absent du GLB |
| `vehicle.json` → `visual` | M0 (minimal), M4 | — |
| `vehicle.json` → `physics` (sauf `chassisGroundProbes`, `chassisCollisionSpheres`, `aerodynamics`, `aerodynamicDragKgPerMeter`) | M3 | — |
| `vehicle.json` → `physics.chassisGroundProbes`, `chassisCollisionSpheres`, `aerodynamics`, `aerodynamicDragKgPerMeter` | M6 | — |
| `vehicle.json` → `audio`, `<pkg>/audio/` | M2 | M4 ajoute `audio.wipers` |
| `vehicle.json` → `dashboardDisplay`, `lapTimerDisplay`, `dashboardLights` | M5 | — |
| `SPECIFICATIONS.md` | M0 crée les titres ; chaque lot remplit **sa** section | — |

**Noms de nœuds produits par M1** (chemins relatifs à la racine de `model.tscn`, à reporter dans la section « Modèle GLB et nœuds » de `SPECIFICATIONS.md`) : `Asset/WheelFrontLeft|FrontRight|RearLeft|RearRight` (origine au moyeu, axe de rotation parallèle à X), sous chacun `<Roue>Caliper` et un pneu seul `<Roue>/Tire`, `Asset/Cockpit/SteeringWheel`, `Asset/Cockpit/Display`, `Asset/Cockpit/Led_00…Led_NN` (ordre de gauche à droite), `Asset/Cockpit/CenterMirror`, `Asset/Body/MirrorLeft`, `Asset/Body/MirrorRight`, `Asset/Body/Windshield`, `Asset/Body/WiperLeft` et `Asset/Body/WiperRight` (bras + balai, origine au pivot ; gauche/droite d'après la position du pivot dans le repère du véhicule), `Asset/Cabin/Harness`, `Asset/Cabin/WindowNet`, optionnel `Asset/Cockpit/LapTimer`. Matériau `BrakeLamps` sur les seuls feux stop.

## Vagues et modèles

| Vague | Lot | Modèle | Dépend de | Parallèle avec |
|---|---|---|---|---|
| 0 | M0 Branche, dossier, squelette | orchestrateur | D1–D4 | — |
| 1 | M1 Préparation du GLB (Blender) | sonnet | M0 | M2, M3 |
| 1 | M2 Audio Studio | haiku | M0 | M1, M3 |
| 1 | M3 Fiche technique et physique | sonnet | M0 | M1, M2 |
| 2 | M4 Habitacle et visuels | sonnet | M1 | M5, M6 |
| 2 | M5 Tableau de bord | sonnet | M1 | M4, M6 |
| 2 | M6 Carrosserie et aérodynamique | sonnet | M1, M3 | M4, M5 |
| 3 | M7 Scénarios, calibrage, généralisation des scripts | sonnet | tous | — |
| 4 | M8 Validation complète et documentation | haiku | M7 | — |

Seul M1 utilise Blender (session unique via le MCP Blender, ou `blender --background --python`). M1, M4 et M5 relancent l'import Godot dans leur worktree (cache `.godot/` propre à chaque copie).

## M0 — Branche, dossier, squelette (orchestrateur)

1. Créer `feature/mercedes-amg-gt3` (D4). Appliquer D1 (`git mv` si renommage).
2. Copier `sound/Mercedes AMG GT3/rss_gtm_mercer_v8.bank` et les `Master*.bank` de la Porsche dans `<pkg>/audio/` (D2 pour le suivi Git).
3. `vehicle.json` minimal qui se charge : `$schema`, `schemaVersion`, `id`, `displayName` « Mercedes-AMG GT3 Evo », `visual` (`scene`, `importedWheelRadiusMeters` provisoire), `physics` copié de la Porsche et marqué provisoire. Pas d'`audio` ni de tableau de bord.
4. `SPECIFICATIONS.md` avec les titres : Références constructeur, Modèle GLB et nœuds, Modèle et réglages RacingGame, Aérodynamique, Écran du tableau de bord et réglages du cockpit, LED du tableau de bord, Masses non suspendues et pneus, Ralenti, Audio, Attribution du modèle.
5. Commit, puis lancer la vague 1.

## M1 — Préparation du GLB (sonnet)

Objectif : un GLB conforme à `vehicles/README.md`, sections « Préparation Blender et GLB » et « Préparer le braquage… », et un `model.tscn` qui charge sans avertissement.

1. Importer le GLB dans Blender, appliquer et supprimer la chaîne de matrices Sketchfab, orienter avant `-Z` / haut `+Y` dans Godot (avant brut = +X). Lire `asset` (auteur, licence Sketchfab) pour la section « Attribution du modèle ».
2. Séparer par îlots de triangles (sommets de même position regroupés pour l'analyse, attributs conservés à l'export) : pneus (`Tyre_Inst`) en quatre, jantes, disques, étriers ; créer les groupes `Wheel*` à l'origine du moyeu, axe parallèle à X ; étriers en `<Roue>Caliper` ; pneu seul en `<Roue>/Tire`, tore net, matériau opaque. Vérifier qu'aucune roue fixe ne reste dans la carrosserie.
3. Isoler et nommer selon les « Contrats figés » : volant, écran, LED individuelles (`Interactive_Lights`), pare-brise (sorti de `windows_Glass_Inst`), rétroviseurs (confirmer `WorldGridMaterial`, lui donner un matériau propre), rétroviseur central (glace + boîtier), harnais et filet (`Net_Share`), les deux essuie-glaces (bras + balai de chacun, sortis de `31 Interior_Details`, origine au pivot du bras). Tous ces éléments existent dans le modèle (voir « Faits établis ») ; ne rien modéliser, sauf le chrono s'il est absent (traité par M5).
4. Feux stop : triangles des optiques arrière concernées dans un matériau `BrakeLamps` rouge émissif ; feux de recul et clignotants sur leurs matériaux.
5. Exporter le GLB dans `<pkg>/` (remplace l'original ; garder la source `.blend` hors Git dans `artifacts/mercedes-amg-gt3/`). Script réutilisable dans `tools/blender/` (séparation de roues par îlots, nettoyage Sketchfab), indexé dans `tools/README.md`.
6. `model.tscn` d'après celui de la Porsche : normaliseur avec `target_dimensions_meters` réels (largeur, hauteur, longueur sourcées), pivots de roue mesurés, `steering_wheel_group_path`, `SteeringWheel`, `DriverEye` (conduite à gauche), `BrakeLightLeft/Right`, `HeadlightLeft/Right`, `Exhaust`.
7. Contrôles : import Godot, `--check-vehicle`, aucun avertissement `VehicleModelNormalizer` > 5 %, rayon visuel du pneu mesuré pour `visual.importedWheelRadiusMeters`, empattement et voies mesurés reportés dans `SPECIFICATIONS.md` (pour M3/M6).

## M2 — Audio Studio (haiku)

1. Inventaire : `dotnet build tools/fmod_bank_inspect -c Release --nologo -v q`, puis l'exécutable sur `<pkg>/audio/rss_gtm_mercer_v8.bank` avec `--master` / `--strings` des Master banks copiées ; sortie dans `artifacts/mercedes-amg-gt3/bank_inventory.json`. Vérifier que les onze événements de la table se chargent et relever les bornes des paramètres.
2. Bloc `audio` : `bank`, `studioMasterBanks`, `studioEvents` (table des « Faits établis »), `studioParameters` seulement pour les bornes qui diffèrent des défauts (`engineExtMaxRpm`, `engineIntMaxRpm`, `transmissionMaxKmh`, `windMaxKmh`), `studioCabinVibrationGain` et `cabinVibration` repris de la Porsche (marqués à régler en jeu), réglages communs du crissement.
3. Vérifier le filtre d'export (`vehicles/*/audio/*`) et le scénario `StudioAudioScenarios` (manifeste) ; si le scénario ne couvre que la Porsche, l'étendre à tous les véhicules découverts.
4. Section « Audio » de `SPECIFICATIONS.md` (provenance de la banque, Master banks partagées, taille et décision D2).

## M3 — Fiche technique et physique (sonnet)

1. Recherche sourcée de l'AMG GT3 Evo (2020 et après) : M159 V8 6,2 L atmosphérique, carter sec ; boîte séquentielle Xtrac 6 rapports en transaxle (rapports, pont) ; propulsion, différentiel autobloquant ; masse homologuée ; réservoir ; dimensions (longueur ≈ 4,75 m, largeur ≈ 2,05 m, empattement 2,63 m : à confirmer) ; freins ; ABS et TC Bosch à niveaux ; cartographies ; limiteur de stand. Choisir une configuration de référence hors BoP et la documenter.
2. Remplir `physics` (hors blocs M6) : `massComponents` (moteur avant central, boîte arrière, répartition réelle ; `driver` 80 kg d'après `DriverEye` quand M1 l'aura posé, sinon estimé et marqué ; `fuel` demi-plein), géométrie, `steering` (chasse, déport, Ackermann, indices FFB : viser le Moza R12, comparer aux valeurs de la Porsche), freins, `pitLimiter`, `fuel`, `engineThermal`, `upshift`, `driverAids`, `cockpit` (niveaux ABS/TC et cartographies de l'AMG), `engine` (courbe de couple, inertie, fluctuation au ralenti, rupteur), `gearbox` (dynamique, embrayage), `differentials`, `suspension`, `tires` (modèles thermiques : partir de la Porsche, dimensions des pneus GT3 avant/arrière de l'AMG), `surfaces`.
3. Méthode : `docs/vehicle-calibration.md` et `vehicles/README.md`, sections « Réglage physique ». Loi de montée et fluctuations du ralenti documentées.
4. Contrôles : `--check-vehicle`, schéma, `-HeadlessOnly`. Sections « Références constructeur », « Modèle et réglages RacingGame », « Masses non suspendues et pneus », « Ralenti », « Écran du tableau de bord et réglages du cockpit » (partie cockpit).

## M4 — Habitacle et visuels (sonnet, après M1)

1. `visual.nodes` (`harness`, `windowNet`, `centerMirror`, `windshield`, `sideMirrors`) avec les chemins de M1.
2. `visual.centerMirrorMode` : `"mirror"` (vrai rétroviseur dans le modèle) ; régler `centerMirrorYawDegrees/PitchDegrees` sur capture. Vérifier ce que le reflet laisse voir par la lunette arrière.
3. `visual.wipers` avec **deux balais** : `blades[0]` → `Asset/Body/WiperLeft` / marqueur `WiperPivot`, `blades[1]` → `Asset/Body/WiperRight` / marqueur `WiperPivot2` ; marqueurs placés dans le même parent que les balais (+Y normal à la vitre, +Z le long du bras au repos). Sens, amplitude, `restAngleDeg` et `phaseDeg` (tandem 0 ou opposition 180) d'après la pose du modèle et des photos ou vidéos de l'AMG GT3 Evo ; vérifier que les balais ne se croisent pas et restent sur la vitre. Un seul moteur (`WiperMotor`, sous la baie, entre les deux pivots). `radiusMeters` et `preloadNewtons` par balai. `audio.wipers` repris de la Porsche. Si un défaut générique apparaît à deux balais (le système en accepte 1 à 4, mais seule la Porsche à un balai a été testée), le corriger dans le code commun avec un scénario.
4. `visual.keychain` : copier `props/capybara_plush.glb` dans `<pkg>/props/`, marqueur `Keychain` sous le rétroviseur central. `visual.cabinLighting` d'après la Porsche, ajusté à l'habitacle. `visual.tireDeformation.tireMeshes` vers les `Tire` de M1.
5. Contrôles Godot ciblés : `tools/verify_wiper.gd`, `verify_center_mirror.gd`, `verify_tire_deformation.gd` (après M7 ils couvriront la Mercedes ; ici, vérifier par une scène `preview.tscn` temporaire, retirée ensuite). Braquage, roulement, feux stop (0,12 → 2,8 → 0,12) selon `vehicles/README.md`, « Valider le nouveau package ».

## M5 — Tableau de bord (sonnet, après M1)

1. `dashboardDisplay` sur `Asset/Cockpit/Display` : gabarit selon D3, taille et `uvOrigin`/`uvSize` mesurés sur les UV du maillage, pages.
2. `lapTimerDisplay` sur `Asset/Cockpit/LapTimer` (ou quad ajouté dans `model.tscn` s'il n'existe pas), gabarit `lapTimer`.
3. `dashboardLights` : barre de régime sur les `Led_*` (seuils d'après la loi de montée de M3, `gearThresholds` si utile, clignotement au passage), voyants ABS, TC, limiteur de stand, carburant bas, alarme moteur, `startupTest`.
4. M5b (si D3 = `amg`) : gabarit `amg` dérivé de `DashboardScreen`, déclaré dans `DashboardLayout`, avec scénario.
5. Contrôles : `tools/verify_dashboard_display.gd`, `verify_dashboard_leds.gd` (aperçu temporaire tant que M7 n'a pas généralisé). Sections « Écran du tableau de bord… » et « LED du tableau de bord ».

## M6 — Carrosserie et aérodynamique (sonnet, après M1 et M3)

1. `python -I tools/generate_chassis_probes.py` sur le GLB préparé → `chassisGroundProbes` (≤ 128 points) ; `chassisCollisionSpheres` d'après l'emprise.
2. `python -I tools/analyze_vehicle_aero.py <glb> --length … --wheelbase …` → surface frontale, porte-à-faux, garde au sol, aile ; `aerodynamics` (corps, refroidissement, carte aéro) et `aerodynamicDragKgPerMeter` d'après des données GT3 publiées, cohérents avec la vitesse de pointe réelle.
3. Contrôle : aucun point de sonde au contact à l'arrêt après affaissement (scénario de contact châssis), `DownforceCornering` avec la Mercedes. Section « Aérodynamique ».

## M7 — Scénarios, calibrage, généralisation (sonnet)

1. Headless (`src/RacingGame.Physics.Headless`) : les scénarios liés au manifeste qui ne testent que la Porsche (`StudioAudioScenarios`, `CabinVibrationScenarios`, `WiperSystemScenarios`, `WiperAudioScenarios`, `KeychainScenarios`, `TireDeformationScenarios`, `DashboardScenarios`, `CockpitScenarios`, `FuelScenarios`, `VehicleContractScenarios`) parcourent tous les véhicules découverts, ou reçoivent un cas Mercedes. `ReferenceVehicle` reste la Porsche.
2. Calibrage Mercedes : `CalibrationScenarios.VerifyDriverAids`, `DynamicsScenarios.DownforceCornering`, accélération, freinage, vitesse de pointe, montée de rapports, tour IA de l'ovale et rejeu déterministe ; seuils tirés des données réelles (documentés dans `SPECIFICATIONS.md`).
3. Scripts Godot `tools/verify_*.gd` codés en dur sur la Porsche (`verify_wiper`, `verify_dashboard_display`, `verify_dashboard_leds`, `verify_tire_deformation`, `verify_center_mirror`, `verify_fuel_menu`, `verify_free_camera`) : argument `--vehicle <id>` ou boucle sur les véhicules ; `tools/verify.ps1` les lance pour les deux voitures.
4. Catalogue des scénarios dans `src/RacingGame.Physics.Headless/README.md`, `tools/README.md`.

## M8 — Validation complète et documentation (haiku)

1. Validation complète unique : `cmd /c "powershell -NoProfile -ExecutionPolicy Bypass -File tools\verify.ps1 -GodotPath .\Godot_exe\Godot_v4.7.2-stable_mono_win64_console.exe -ImportAssets > %TEMP%\rg_verify.log 2>&1"`, puis filtrer le journal. Diagnostiquer tout échec (comparer à `main` avec `git stash` si besoin).
2. Documentation : `README.md` (liste des voitures), `vehicles/README.md` (exemples citant la Mercedes là où c'est utile, procédure Sketchfab si M1 l'a outillée), `docs/*.md` concernés, `controls.md` si des actions ont changé, `SPECIFICATIONS.md` complet.
3. Compte rendu avec la liste des essais restant à faire par l'utilisateur : FFB sur Moza R12 (ressenti, ABS au volant), son intérieur/extérieur et vibreurs, rétroviseurs, essuie-glace, écran et LED, peluche, export Windows Desktop.
