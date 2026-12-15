# Contrôles de RacingGame.Physics.Headless

Les sections ci-dessous donnent les seuils et leur raison, les scénarios de référence et les traces produites. La suite complète est lancée par [`Program.cs`](Program.cs) ; le nom de la méthode permet de retrouver les assertions et les données d’essai.

Scénarios ciblés :

- `runtime DirectInput` (`DirectInputRuntimeScenarios.VerifySimulatedLifecycle`) : cadence 400 Hz du worker simulé, statut et arrêt du thread après `Dispose`, sans Godot ni périphérique. Lancement seul : `--directinput-runtime`.
- `glisse avant de se retourner` ([`RolloverScenarios`](RolloverScenarios.cs)) : cercle de 35 m à vitesse croissante sur sol plat (quatre voitures) et replay du joueur où l'IndyCar se retournait au virage 6 de Long Beach (`replays/`, commandes rejouées) ; inclinaison de caisse sous 12°.
- `mouvement de caisse` (`VehicleBodyMotionScenarios.RestAndAcceleration`) : force au repos, dérivée d’une accélération constante, reset.
- `composition de session` ([`SessionCompositionScenarios`](SessionCompositionScenarios.cs)) : spawn, priorité des commandes, refus d’une fabrique sans solveur.
- Scénarios « physique : » ([`PhysiqueModeleScenarios`](PhysiqueModeleScenarios.cs), références analytiques dans [`PhysiqueAnalytique`](PhysiqueAnalytique.cs)) : cas H, S, V, K et T des contrats C1 à C4 de `docs/plans/etudes/migration-physique/` pour le mode opt-in `physicsModel` (plan 108). Les cas H, V, K, T1 à T10, T12 et les bancs passent. Filtre : `RG_ONLY="physique : "`.
- Scénarios « parc : » ([`ParcCouverture`](ParcCouvertureScenarios.cs), références dans [`ParcAnalytique`](ParcAnalytique.cs)) : matrice de couverture du plan 109 (trains indépendants et liés, compliance, surfaces, états du pneu, montes). Chaque cas passe sa référence analytique puis mesure le code de production ; les six cas « parc : trains » et les trois cas « parc : liés » mesurent le code de production ([`ParcTrains`](ParcTrains.cs), [`ParcLies`](ParcLies.cs)) ; références et tolérances intouchables. Le cas « parc : IndyCar embrayage » ([`ParcIndyCar`](ParcIndyCar.cs)) vérifie que l'embrayage de l'IndyCar recolle après un patinage à pleine charge ; `fingerprints/solver-m1.json` porte les empreintes du mode nouveau (`PhysicsModelRevision`). Filtre : `RG_ONLY="parc : "`.
- Scénarios « lien : » ([`LinkScenarios`](LinkScenarios.cs)) : protocole, dialogue, options à distance, pause liée, recommencer et quitter, rupture, autonome, session liée. Ils ouvrent un vrai tube dans le même processus, sans Godot ni fenêtre ; filtre : `RG_ONLY="lien :"`.
- Scénarios « natif : » ([`NativeHostScenarios`](NativeHostScenarios.cs), suite complétée dans [`NativeHostScenarios.Api2.cs`](NativeHostScenarios.Api2.cs)) : API C version 12 (cycle, erreurs, requête de session, dossier et verrou, lien, souris et affichage, repère de route `rg_host_road_frame`, état de route `rg_host_road_overlay`, textures et traces), constantes de `rg_host.h`, touches physiques (`rg_keys.h`, `rg_win_keys.h`). « natif : rejeu à pas fixe » ([`NativeHostScenarios.Replay.cs`](NativeHostScenarios.Replay.cs)) : deux rejeux par l'API C avec `offline_step` = 1, images de 1/60 s, horloge virtuelle figée puis avancée de 50 ms entre deux images ; positions de la caisse exigées identiques au bit près. Filtre : `RG_ONLY="natif :"`.
- Scénarios « client de référence : » ([`ReferenceClientScenarios`](ReferenceClientScenarios.cs)) : un client Python (`tools/reference_client/`, ctypes, en-têtes `rg_*.h` seuls) joue Sebring sec, sous la pluie avec trois adversaires, puis le rejeu de la partie, par l'API C seule. Liaison C (tailles et offsets des `static_assert`), couverture des vues (sans DLL, chaque feuille de vue, export et événement classé dans `besoins.json`), API seule et besoins couverts, un seul contrôle sur une seule partie (aucun fichier du jeu, symbole hors API, jeton de matériau ; exports appelés ou exemptés ; aucun besoin absent ni manque). La DLL NativeAOT est produite si périmée (MSVC requis) ; durée de la partie : environ 1 minute 30 en temps réel (10 s sec, 10 s pluie, 31 s d'enregistrement du rejeu, rejeu) ; à mesurer à la première exécution.

## Exécuter et diagnostiquer

Depuis la racine du dépôt, SDK .NET 10, sans Godot :

```powershell
dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles content/vehicles
```

Sans `--vehicles`, le dossier des packages est `vehicles` à côté du binaire s’il contient un package, sinon `content/vehicles` du dossier courant. Sans `--stages`, les circuits sont lus dans `stages` à côté du dossier des packages, sinon à côté du binaire. La suite exécute le contrat générique (`VehicleContractScenarios`) sur chaque package, puis les calibrations sur la Porsche 992 (`ReferenceVehicle` dans `Program.cs`), avec Imola 2024 pour les scénarios qui exigent un circuit. Les scénarios sans circuit utilisent une piste plate synthétique (`FlatTrack`). Pas par défaut : 400 Hz (2,5 ms), avec comparaisons à 800 Hz (1,25 ms). Code de sortie : `0` si tout passe, `1` si un contrôle échoue, `2` pour une erreur d’usage ou de chargement.

- **Contrat de véhicule** (`contrat des véhicules`), par package, à 400 Hz sur asphalte plat : manifeste validé ; 10 s au ralenti (vitesse < 0,1 m/s, hauteur stable à 5 mm entre 5 et 10 s) ; plein gaz en 1re pendant 5 s (> 5 m/s, régime ≤ zone rouge + 5 %) ; arrêt depuis 30 m/s en moins de 10 s ; volant à gauche à 15 m/s (lacet positif) ; couple FFB fini et inférieur à 500 N·m ; fichiers de banque présents.
- **`--check-vehicle <id>`** : validation du package puis fonctions présentes ou absentes. Les marqueurs de `model.tscn` (`DriverEye`, `SteeringWheel`, `WiperPivot`, `Keychain`, phares, feux, `Wheel*`) sont relevés par `\[node name="(\w+)"`. Code non nul si le package est invalide.
- **`--stage <id>`** : ne lance que les contrôles propres au circuit : franchissements chronométrés et rejeu avec un solveur de test ; pour `sebring`, aussi la carte de gomme, `SebringScenarios` (tour à 400 Hz ; les contrôles de chemins, vibreurs et stands d’Imola sont retirés, à réécrire sur Sebring), les trois contrôles d’IA, la fiche cible et les vibreurs de l’habitacle et du support capot. `tools/verify.ps1` lance un processus de ce type par circuit.
- **`--chassis metrics|queries|cpu`** : mesures de caisse (`ChassisContactScenarios.Measure`), sans suite. Incompatible avec `--stage`.
- **`RG_ONLY="<fragment>"`** ne lance que les contrôles dont le libellé contient le fragment ; plusieurs fragments se séparent par `|`. Un filtre qui ne retient aucun contrôle affiche `FAIL  RG_ONLY=… : aucun contrôle ne correspond` et rend `1`. `tools/verify.ps1` l’ignore ([`CheckFilter`](CheckFilter.cs), contrôlé par `CheckFilterScenarios`). **`RG_LIST=1`** affiche les libellés sans rien exécuter.
- **`RG_SKIP="<fragment>"`** (même syntaxe) exclut les contrôles dont le libellé contient un fragment, et affiche `SKIP  <libellé> (RG_SKIP)` pour chacun. `tools/verify.ps1` transmet cette variable à la suite.

| Variable | Effet |
|---|---|
| `RG_ONLY`, `RG_SKIP` | fragments séparés par une barre verticale ; aucun contrôle retenu = `FAIL` |
| `RG_LIST=1` | `LIST  <libellé>` par contrôle retenu, rien n’est exécuté |
| `RG_JOBS` | processus simultanés ; défaut : nombre de processeurs logiques ; `0` = tout dans le processus courant (débogage) ; banc : toujours 1, et `0` relance le processus si `DOTNET_gcConcurrent` n’y vaut pas `1` |
| `RG_ORDER` | vide = plus longs d’abord (durées de la passe précédente) ; `declaration` ; `reverse` ; `shuffle` ou `shuffle:<graine>` (graine affichée) |
| `RG_RESULTS` | fichier de résultats ; défaut `<bin>/headless-runs/last.tsv` (`last-bench.tsv` au banc) |
| `RG_GUARD_SECONDS` | délai de garde par processus, défaut 1 800 s |
| `RG_CULTURE` | culture imposée au processus (preuve) ; défaut : culture invariante |

Sorties : par contrôle, `<VERDICT> [<s> s] <libellé>[: message]` avec `PASS`, `FAIL`, `ECART` ou `AVERT` (banc seulement) ; en fin, `DUREE`, `Résultats : <chemin>`, la liste des `FAIL` et le total. Code de retour : `0` si aucun `FAIL`, `1` sinon, `2` pour un argument ou un libellé inconnu. Le fichier de résultats (UTF-8 sans BOM) porte une ligne `verdict<TAB>empreinte<TAB>secondes<TAB>libellé` par contrôle, triée par libellé. L’empreinte couvre le verdict, le message et la sortie, hors lignes `~`.
- **Diagnostic d’un `FAIL`** : chercher le libellé dans `Program.cs` ou `Registres/`, lire le message et l’assertion. Vérifier véhicule, terrain, commandes et unités avant de toucher au solveur ou à un seuil.

### Lanceur, banc et preuve

Un processus par contrôle, `RG_JOBS` processus à la fois ; `tools/verify.ps1` lance cette suite en une seule commande, qui couvre tous les circuits. Un contrôle qui dépasse `RG_GUARD_SECONDS` (1 800 s) sort en `FAIL` et son arbre de processus est tué. Une exception, un processus planté ou sans verdict restent `FAIL`.

**Banc** (`--bench`, même commande) : un contrôle à la fois, `RG_JOBS` ignoré, rien d'autre sur la machine, GC concurrente du jeu (`DOTNET_gcConcurrent=1` ; avec `RG_JOBS=0` ou `--run-check`, le banc se relance dans un processus enfant : poser la variable avant lancement pour le déboguer directement). Il porte les mesures de temps réel ou de coût : coût de `Step` de l'eau et des plats à 4 000 Hz, cadences FFB, retards des axes, zéro allocation de la boucle, fréquences par défaut. Un seuil non tenu sort en `AVERT` (code 0) ; les autres exceptions restent `FAIL`. Liste des bancs : `RG_LIST=1` avec `--bench` (20 contrôles, dont trois bancs du peloton de 31 adversaires : tous du mode nouveau, grille mixte des quatre voitures, tous d'origine pour référence de coût ; `RealtimeBench.Peloton`, sec puis pluie et gomme, série puis 2 travailleurs, 1 000 pas/s à ±1 %, p99 du retard ≤ 1,0 ms, 0 lot abandonné, 0 octet ; la suite en compte 435). Durées mesurées : suite ~150 s, banc ~70 s. Les verdicts du banc dépendent de la machine ; un `AVERT` de cadence se confirme au repos.

Preuve de déterminisme et empreintes entre processus, ordres, cultures : section « Déterminisme et preuve » ci-dessus, `tools/headless-proof.ps1` et `tools/compare-headless.ps1`.

**Durée** : chaque ligne `PASS`/`FAIL` affiche entre crochets la durée du contrôle.

### Outils hors suite

Chacun s’exécute seul, sans suite, et rend `0` (`2` pour un usage invalide) ; `Program.cs` et `HeadlessOptions` fixent les combinaisons admises.

- **`--build-rubber-map --stage <id>`** (avec `--car-laps` 600, `--spread` 0,35 et `--seed` 1 par défaut, refusés sans `--build-rubber-map`) : calcule la gomme de fin de week-end d’après un tour de l’IA à 85 % sur la Porsche et écrit `rubber.bin` dans le dossier du circuit et met à jour la section `rubber` de son `stage.json` (`RubberBaselineTool.Build`). **`--build-drainage-map --stage <id>`** écrit de même `water.bin` et la section `water` (`DrainageMapTool.Build`).
- **`--road-frames <id> <sortie.json>`** : exporte les repères de la route, la matrice GLB vers ISO et 200 vérifications de projection (`RoadFramesTool.Export`).
- **`--bank-report <id>`** : relevé seul du dévers (99ᵉ centile et maximum à 0 et ±3 m, plages > 20°) et de la différence seconde des hauteurs (±6 m) le long de la route ; aucune correction (`BankReportTool.Report`).
- `rg_frame_view.h` est généré hors du banc, par `dotnet run --project src/RacingGame.HeaderGenerator -c Release -- --write`. **`RG_NATIVE_HASH_OUT=<fichier>`** écrit dans ce fichier l’empreinte du solveur calculée par le scénario natif.
- **`--offtrack-calibration`** : tableau de la décélération, de la distance d’arrêt, du g latéral et de l’enfoncement sur herbe, gravier, sable et terre, puis les mesures d’adhérence hors piste (`SoilScenarios.ReportCalibration`, `OffTrackGripScenarios.ReportCalibration`).
- **`--calibrate <véhicule>`** avec `CAL_BALANCE=1` (`ReportBalance` : cercles de 80, 160 et 300 m à plusieurs vitesses) ou `CAL_TRAIL=1` (`ReportTrailBrake` : freinage dégressif en virage) : rapport seul, sans les contrôles d’aides. `CAL_BALANCE_DEBUG=<rayon>/<km/h>` et `CAL_TRAIL_DEBUG=<g latéral>/<frein>` (nombres formatés comme dans le code) trace un pas sur 20 du cas désigné ; avec `CAL_TRAIL=1`, `CAL_TRAIL_CLOSED=1` compare des amortissements de lacet et `CAL_TRAIL_VARIANTS=1` des variantes de véhicule.
- **`RG_DUMP_SIMS=1`** : `FrontiereSimulationsScenarios` affiche les hachés de référence des simulations (`DUMP <nom> 0x…UL`) avant de les comparer.
- `--write-session <véhicule|-> <spéciale|-> [--replay fichier] [--content racine] [--set option=valeur]` : écrit la requête de session du dossier utilisateur Godot (`SessionWriter`), comme le launcher ; utilisé par les scripts `tools/godot` (qui entrent ensuite `Main.tscn`) et `hitch-lap.ps1` (`--session`). La dernière ligne de la sortie est le chemin écrit.

## Véhicules : Porsche 992 et Mercedes-AMG GT3

`ReferenceVehicle` reste la Porsche (`2024_porsche_992_gt3_r`) ; `SecondVehicle` (`mercedes_amg_gt3`) reçoit un cas pour chaque scénario lié au manifeste. Une valeur propre à une voiture est un paramètre du scénario, jamais un `if` sur l’identifiant.
- **Audio Studio** : Mercedes, profil, rôles et banque `audio/rss_gtm_mercer_v8.bank` (`shared: false` saute les contrôles indépendants du véhicule).
- **Vibrations d’habitacle** : Porsche, retard avant-arrière à ±1 pas ; Mercedes, bloc `cabinVibration` et bosse de 30 mm, retard à ±2 pas (empattement 2,63 m, front arrière détecté à 20 % du pic).
- **Essuie-glaces** : Porsche, 1 balai (`Asset/WIPER_329`) ; Mercedes, 2 balais (`WiperLeft`, `WiperRight`, pivots `WiperPivot` et `WiperPivot2`, balayages 75° et 55°).
- **Cockpit** : Mercedes, ABS à 12 niveaux (8), TC à 12 (6), 10 niveaux de pédale, 3 cartographies. Modulateur ABS avec `strictDepthOrder: false` (profondeur avant quasi plate, 0,30 à 0,35) et `cycleRateTolerance: .25` (écart 400/4 000 Hz de 23 %, contre 11 % pour la Porsche).
- **Tableau de bord** : Mercedes, `AmgPackage` ; retour de puissance du limiteur de stand borné par la courbe de couple (665/490 du couple maximal, rupteur compris).
- **Carburant** (`FuelScenarios`) : masses dérivées des composants du manifeste, sans littéral de réglage (vide = composants hors carburant, pilote compris ; plein = vide + capacité ; défaut = demi-plein). Porsche, 1 240 kg sans carburant, 1 326 kg à plein, répartition avant qui augmente (réservoir à l’avant) ; Mercedes, 1 275 kg, 1 319 kg au demi-plein, 1 363 kg à plein, répartition avant qui diminue (réservoir à l’arrière).
- **Appui et sondes** (Mercedes) : `DynamicsScenarios.DownforceCornering` (rayon 80 m, pic en g affiché sans seuil) et `RestingChassisClearance` (1 à 128 sondes `chassisGroundProbes`, aucun appui après 3 s sur sol plat).
- **Calibrage** (`CalibrationScenarios.VerifyDriverAids`, `VerifyPerformance`) : Porsche, aides ; Mercedes, aides et performance.
- **Visuels** (`visual.*`) : Porsche et Mercedes ; quatre pneus distincts exigés dans le manifeste AMG.

**Bandes de performance de la Mercedes** (`PerformanceBands`, tirées de `SPECIFICATIONS.md` : 550 ch, 1 285 kg avec pilote, rupteur de 6e pour ≈ 288 km/h théoriques) : 0-100 km/h de 3,0 à 3,8 s (mesuré 3,25 s ; presse ≈ 3,2 s) ; 0-200 km/h de 8,0 à 10,5 s (9,05 s) ; vitesse atteinte de 255 à 295 km/h (270 km/h en fin de fenêtre) ; 200-0 km/h de 70 à 105 m (85,7 m, soit 1,8 g de moyenne avec l’appui) ; premier passage de 70 à 110 km/h (87 km/h). Rapports, voies, freins et courbe moteur sont des estimations : bandes larges tant que la télémétrie manque. `RG_ONLY="Mercedes"`.

## Aérodynamique

```powershell
$env:DOTNET_TieredCompilation = '0'
dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles content/vehicles --aero verify
```

`--aero verify` isole les cas aérodynamiques, qui tournent aussi dans la suite complète. Trois essais : appuis GT3 (rapport de pression à 100 et 200 km/h, moment autour du CoM, couple de colonne) ; effet de sol GT3 (plongée et balance au freinage, perte d’appui en vol, décrochage avec hystérésis) ; DRS de prototype synthétique (rejeu exact, convergence 400/800 Hz, zéro allocation sur 4 000 pas). Guide : [`AeroScenarios`](AeroScenarios.cs) et [guide de calibration](../../docs/aerodynamics.md).

## Pneus, freinage et suspension

Seuils clés :

- **Gomme** (`RubberDepositScenarios`, `RubberScenarios`) : format, interpolation, rejet des fichiers invalides, tour d’ovale rejoué au bit près (`ReplayLap`). `RubberScenarios` ajoute l’interpolation, la publication, l’adhérence en virage établi et le déterminisme du solveur. Carte Sebring (`RubberBaselineTool.VerifySebringMap`, allure 0,7 : à recalibrer) : moyenne sous les roues de l’IA > 0,6, moyenne à 4 m < 0,2, et plus de billes à l’extérieur qu’à l’intérieur des cinq virages les plus serrés (rapport > 2).
- **Modèle à brosses** (`TireBrushScenarios`, Porsche sèche) : raideur de dérive égale à `3/tan(α*)` à 2 % près ; Fy culmine à μFz à α* ; pic de Mz avant 60 % de cet angle ; freinage à κ = −0,10 sous 4° retire plus de 20 % de l’effort latéral.
- **Brosse discrétisée** (`BrosseDiscretiseeScenarios`, `Registres/TireStateChecks.cs`, plan 123) : « brosse discrétisée : adhérence stationnaire et chasse », « cadences 400 à 4 000 Hz » (écart adhérence 3,3e-6, au pic et au-delà 1,1e-5), « cas de référence du prototype », « ondulation de Mz », « copie d'état au bit », « finitude », « marche arrière » (M_b opposé à 1e-4 près) et « zéro allocation ». Filtre : `RG_ONLY="brosse discrétisée"`. Le scénario « brosse parasite » contrôle l'absence d'alternance de Fx et Mz au-delà du pic.
- **Pression MF-Tyre 6.1** (`TireStateChecks.cs`) : « pression : lois MF 6.1 » (raideur radiale, carcasse et facteur de μ) et « pression : couple de colonne et pression (Porsche 992 GT3 R) » (couple de colonne de 1,45 à 1,95 bar, bande −25 % / −1 %). Filtre : `RG_ONLY="pression :"`.
- **Saturation selon la charge** (`LoadDependentSaturation`, exposant 0,3) : `α* = α*0 × 2^0,3` à charge relative 2. Mesures : α* 6,50/8,00/9,85° à charge 0,5/1/2 ; pics Fy/Mz à charge 2 : 9,82/3,35°. Zéro allocation sur 10 000 appels de `ScaleForLoad`.
- **Température, pression, usure** (`SpatialTireState`) : 24 cellules par roue, cohérence 400/800 Hz, zéro allocation.
- **Plats de pneu** (`TireFlatSpotScenarios`) :
  - `State` : plat centré à 1 %, aucun plat sur un tour, pas de motif (< 2 % d’un blocage).
  - `Lockup` : freinage à 180 km/h pendant 0,8 s, plat avant entre 0,1 et 3 mm, écart < 15 % entre 400 et 4 000 Hz.
  - `LockupShipped` (valeurs livrées, 4,5 mm/MJ, 3 mm) : blocage de 0,5 s laissant 0,336 mm, de 1,5 s laissant 1,147 mm (cibles 0,2 à 0,5 mm et au moins 1 mm).
  - `Cost` : surcoût d’environ 5 % du pas à 4 000 Hz, échec au-delà de 7 % ; contrôle isolé.
  - `RollingLoad` (blocage de 0,8 s à 180 km/h, plat d’environ 1,4 mm) : composante à la fréquence de roue au moins 10 fois celle du parcours sans plat (Goertzel).
  - `SteeringCue` : `VerticalNm` d’au moins 0,0015 N·m par mm de plat (mesure 0,0027), 10 fois le niveau sans plat ; plat arrière au moins 5 fois plus faible ; part de `VerticalNm` d’au moins 30 % (mesure 42 %).
- **Carcasse** (`TireCarcassScenarios.Verify`) : relaxation de 63 % après une longueur de relaxation, identique à 400 et 4 000 Hz ; échelon de dérive sans dépassement à ζ = 1 et 2 ; virage R60 m à 79 km/h, cohérence à 5 %.
- **Carrossage** (`CarrossageScenarios.Verify`, plan 120) : en ligne droite à 100 km/h, ΔFy = Fy(avant gauche) − Fy(avant droite) avec et sans les clés `physicsModel` de carrossage, écart = −C_γ Σ γ Fz (20 %) ; anciennes clés de `tires.*Model` refusées. Ancien contrôle supprimé : poussée arrière à 150 km/h (non enregistré)
- **Échauffement** (`TireThermalScenarios`) : freinage à 80 % de 216 km/h sans blocage, disques au-dessus de 60 °C, bande gagnant moins de 15 °C par essieu (environ +3 °C à l’avant), puis 30 s sur R120 m à 151 km/h.
- **Fiche cible** (`TireTargetSheetScenarios`, tour de Sebring : bandes d'origine retirées, à recalibrer) : g latéral établi à 80, 150 et 220 km/h (1,50/1,64/1,78), freinage ABS de 250 à 80 km/h (118 m en 2,61 s), quasi-statique 121 s. Les cibles GT3 sont des estimations : le scénario affiche l’écart et n’asserte que des gardes. `RACINGGAME_TIRE_TARGET_REPORT=1` produit le rapport sans assertion.
- **Cinématique de suspension** (`SuspensionKinematicsScenarios`, `RG_ONLY="cinématique"`) : double triangle, Ackermann, centre de roulis, crémaillère, ancrages des deux voitures. Seuils dans le [README physique](../RacingGame.Physics/README.md#cinématique-de-suspension).
- **Hub de suspension** (`SuspensionHubScenarios`, `RG_ONLY="hub de suspension"`) : instantané identique aux grandeurs du solveur, sans effet sur la simulation.
- **Cinématique intégrée** (`SuspensionIntegrationScenarios`, `SteeringRackScenarios`, `VehicleKinematicsScenarios`, Porsche, `RG_ONLY="cinématique intégrée"`) : centre de roulis, transfert de charge géométrique et anti-plongée au freinage ; conservation de l’énergie et cohérence 400/2 000 Hz ; égalité avec un manifeste sans bloc de cinématique (Porsche et Mercedes), refus des blocs invalides, guide vertical équivalent au guide coulissant ; direction par la crémaillère (pivot équivalent, Ackermann, butée, partition du couple) ; zéro allocation.
- **Autobloquant à rampes** (`RampLsdScenarios`, `RG_ONLY="autobloquant"`) : formule, lecture du manifeste, virage lent en traction.
- **Audit de la transmission et de la direction** (`TransmissionAuditScenarios`, `RG_ONLY="transmission :|direction : courbe"`) : convention de précharge de l'embrayage sans rampes, visco-coupleur sans plafond, constantes de pilotage lues du manifeste, rayon des roues motrices dans la boîte, courbe d'assistance de direction.
- **Émissions de pneu** (`TireEmissionScenarios`, Porsche) : burnout à l’arrêt, gravier et terre, sol mouillé (vapeur et gerbe), coût à 4 000 Hz.
- **Crissement** (`TireSquealScenarios`, par package, contrôles indépendants du véhicule sautés si `shared: false`) : de la glisse des pneus simulés au niveau des boucles `skid` (silencieux tant que le pneu tient, audible dès que la voiture sort large), bloc `squeal` des composés, correspondance et valeurs refusées.
- **Rayon par essieu** (`WheelRadiusScenarios`) : GT3 R avec `physics.frontWheelRadiusMeters` = rayon arrière − 0,03 m ; au repos le centre avant baisse de 30 ± 2 mm ; hors 0,1 à 1,5 m, refus.

Plats : `RG_ONLY="plats de pneu"` ; ressenti ABS seul : `RG_ONLY="ABS ressenti"`.

## Pneus : composés, pluie et constantes

- **Composé par essieu** (`TireCompoundScenarios`) : les profils sec et mouillé de la Porsche, résolus depuis `tires.compound` et les multiplicateurs de surface, égalent les valeurs de référence (tolérance relative 1e-5) sur les deux essieux ; une surface sans grip n’hérite pas du composé ; un `compound.rear` ne touche que l’arrière ; un composé sans grip ou sans angle de glisse est refusé.
- **Pneus pluie** (`WetTireScenarios`, Porsche et Mercedes) : sans bloc `compounds`, specs identiques au `slick` ; composé inconnu, champ inconnu dans `modelOverrides` ou évacuation supérieure aux sculptures refusés ; sous intensité 50 (R 30 m), le pneu pluie gagne au moins 25 % d’accélération latérale et en perd 10 à 25 % sur le sec ; sous 1,5 mm à 200 km/h, λ du pneu pluie neuf < 0,1 et début d’aquaplanage usé à 70 % au moins 15 % plus bas.
- **Constantes du manifeste** (`TireConstantsScenarios`) : `wheelInertiaKgM2`, `staticStiffness`, `staticVelocityDamping` et `longitudinalSlipStiffness` absents du `vehicle.json` de la Porsche prennent les défauts 1,35 / 95 / 0,85 / 5,2 et donnent le même état final ; le chargeur refuse les valeurs nulles ou négatives.
- **IA mouillée** (`WetAiScenarios`, Sebring, Porsche, I 50, pace 0,7) : le slick boucle sans sortie de piste, 40 à 90 % plus lent que sur le sec (estimation de 8 à 25 % ; mesure : le slick mouillé garde 31 % de son adhérence latérale) ; les pneus pluie sont plus rapides que le slick ; profil et tour secs inchangés au bit près ; couple de colonne sous 2 mm d’eau à ± 5 % de `TarmacWet`.

## Terrain, eau et collisions

- **Terrain importé** (`StageSetupScenarios.Verify`) : manifeste v1 de la Porsche encore lisible ; pose de départ calculée (rapport 1, sur l’axe, hauteur au sol, départ dégagé) puis lancement en restant sur l’asphalte avec un couple de direction valide ; le BVH ne dépend pas d’un tableau modifiable de l’appelant et accepte des barrières fournies séparément de la surface.
- **Drainage** (`DrainageScenarios`) : format RWB1 (aller-retour au quantum près ; fichier tronqué, version ou signature inconnue → `InvalidDataException`). Terrain à 2 % avec une cuvette de 10 mm : capacité au centre 10 mm ± 0,5, nulle à 2 m, pente latérale 0,02 ± 0,002 hors cuvette. Sebring (`DrainageScenarios.Sebring`) : capacité médiane < 0,5 mm, au moins une cuvette > 2 mm.
- **Eau sur la piste** (`TrackWaterScenarios.Verify`, route droite de 1 km, dévers 2 %) :
  - bilan de masse sur 30 min (écart < 1e-4) ;
  - film d’équilibre à 5 m de l’axe après 15 min : 0,05 à 0,3 mm à I 10, 0,4 à 1,2 mm à I 50, 1 à 3 mm à I 100 ;
  - cuvette de 10 mm pleine sous I 50, plus de 5 mm 10 min après l’arrêt ;
  - séchage sans voiture, sous 0,05 mm entre 10 et 40 min ;
  - trajectoire de 30 passages à 50 m/s : ligne sèche au moins deux fois plus vite qu’à 2 m ;
  - déterminisme (empreintes, TimeScale 20).
- **Température saisonnière** (`SeasonTemperatureScenarios.Verify`, « eau sur la piste : température saisonnière (évaporation, chronologie) ») : clés de `WeatherPresets.Create(..., dryAirC)` et `HostConditions.AirTemperatureC` (valeurs, `Dry`, égalité avec la surcharge à 18 °C, valeurs refusées) ; évaporation du bas-côté après 300 s de météo à −5, 18, 20 et 45 °C (± 0,001 mm, calcul à la main du contrat) ; film sur la chaussée séché à 0, 18 et 35 °C, durées strictement décroissantes.
- **Coût de l’eau** (`TrackWaterScenarios.Cost`) : 0 octet alloué, `Step` < 20 µs sur 9 800 × 96 cellules (≈ 18 µs isolé).
- **Aquaplanage gradué** (`AquaplaningDepthScenarios`) : λ croît entre 0,5, 1,0 et 2,5 mm d’eau (saturation).
- **Adhérence mouillée** (`WetGripScenarios.Verify`, Porsche, route de 4 km, 400 Hz) : λ du slick à 1,95 bar, 3 mm ≥ 0,5 à 95 km/h et ≤ 0,1 à 65 km/h ; distance de freinage ABS 200-50 km/h strictement croissante pour 0 ; 0,05 ; 0,3 ; 1 mm ; roues avant à λ ≈ 0,6, couple d’auto-alignement en baisse d’au moins 40 % par rapport à 0,05 mm ; 0 octet par pas.
- **Catalogue de surfaces** (`SurfaceCatalogScenarios`) : chargement de `surfaces.json`, correspondance matériau-surface, bornes refusées.
- **Sol meuble** (`SoilScenarios`, Porsche) : arrêt, enfoncement, échouage et glisse. `OffTrackFfbScenarios` : texture et chasse du retour de force hors piste.
- **Adhérence hors piste** (`OffTrackGripScenarios`, Porsche) : contamination et bilan de dépôt, freinage, virage, vibreurs et pneus sales.
- **Débris** (`TrackDebrisScenarios`) : dépôt, retour sur piste et balayage ; adhérence en virage ; format de fichier et rejeu.
- **Requête de terrain** (`TerrainRegionScenarios`) : requête par emprise identique au bit, majorant des hauteurs (sondes de caisse).
- **Vibreur de Sebring** (`KerbScenarios.KerbCrossing`, premier vibreur franchissable en ligne droite trouvé par `KerbSite`, contrôle « vibreurs : Porsche sur le premier vibreur en ligne droite de Sebring ») : lacet et réponse de l’essieu arrière à 80, 120 et 160 km/h pour six réglages d’amortisseurs (×1, ×0,6, ×1,6) et de ressorts (×1, ×0,75), comparés à la même course sur asphalte plat ; mesures affichées.
- **Roues face à un mur** (`CouvertureRouesScenarios`, « contacts de caisse : roues dans l'enveloppe des sphères ») : pour chaque véhicule et chaque direction horizontale, un mur vertical touche une sphère de caisse avant que la roue (cylindre aux coins de l’empattement et des voies) n’y entre de plus de 2 cm. Le bas des roues n’a pas à être couvert : le terrain passe par les pneus et les sondes de caisse.
- **Collisions** (`CollisionsScenarios`) : choc frontal à 10 m/s (quantité de mouvement, séparation = e × approche, interpénétration), sans contact à 200 m (identique au bit à des voitures indépendantes), zéro allocation avec 5 voitures en contact, poussée de 5 s (interpénétration bornée par la tolérance), énergie cinétique jamais augmentée par un contact, contacts les plus profonds gardés au-delà de huit. Le filtre du retour de force est identique en cadence régulière et en rafales (`FfbProcessingScenarios.FilterIgnoresWallClock`).
- **Météo et rejeu** (`WeatherReplayScenarios.Verify`) : session de 2 min sous `PassingShower` ×20, enregistrée, relue puis rejouée sur un circuit sec : empreinte du solveur et `TrackWaterState.ContentHash` identiques ; composé inconnu refusé.
- **Météo** (`WeatherScenarios`) : échelle d’intensité, interpolation, préréglages, `Random`, validation, zéro allocation ; `FrontendWeatherScenarios` (client Frontend) : extrêmes sec et pluie maximale, lissage monotone, bande droite de 100 m.
- **Ciel** (`SkyEphemerisScenarios`, « ciel : éphéméride ») : temps sidéral, soleil, lune et phase (exemples Meeus 12.a, 25.a, 47.a, 48.a, 49.a), pleine lune de 2026, culminations de Daytona et de Sebring, directions monde.
- **Ciel** (`SiteClockScenarios`, « ciel : horloge du site ») : `LocalToUtc` (trou, répétition, hiver), fuseau inconnu, `site.json` de Daytona.
- **Ciel** (`SkyLightScenarios`, « ciel : éclairage ») : cas de référence de `docs/plans/archives/87-heure-date-ciel/contrat-eclairage-ciel.md` (48°, 5°, 90°, 0°, −20°, `RefEv`).
- **Ciel** (`SessionClockScenarios`, « ciel : horloge de séance ») : cas de référence de `docs/plans/archives/90-temps-qui-avance/contrat-horloge-seance.md` (×60 sur une nuit, retour à l'heure d'hiver ×10, ×1 à 0 s, seuils de `SkyStepper`, rejeu ×30 à 600 s, ancien fichier en mode 0).
- **Ciel** (`NightSkyScenarios`, « ciel : nuit ») : cas de référence de `docs/plans/archives/89-nuit-lune/contrat-nuit-modele.md` (loi de phase, lune au zénith et sous l'horizon, soleil 48°, Polaris à Road Atlanta, règle des phares).
- **Ciel** (`ClimateScenarios`, « ciel : climat ») : cas de `docs/plans/archives/91-saisons-road-atlanta/contrat-climat.md` (température du jour, interpolation mensuelle circulaire, préréglage proposé et déterminisme du tirage, brume matinale, air chaud).
- **Ciel** (`SeasonScenarios`, « ciel : saisons ») : cas de `docs/plans/archives/91-saisons-road-atlanta/contrat-phenologie.md` (feuillage, couleurs d'automne, floraison, décalage en latitude, semi-persistant, herbe).

## Session, commandes et présentation

- **Traces de glisse** (`SkidMarkScenarios`) : espacement de 5 ± 1 cm au freinage bloqué ; aucune trace tant que le pneu tient (pic d'adhérence compris, appui tenu à 94 % de la vitesse limite sur un cercle de 100 m) ni en glissement lent, trace dès que la voiture sort large ; sous ABS, aucun point intense et 2 % au plus des points d'une roue bloquée sur le même freinage ; aucune trace en roue libre à 50 km/h, file SPSC sans perte sous sa capacité.
### Hôte, options et frontière

- **Options** (`OptionsScenarios`, préfixe « options : ») : catalogue (identifiants, groupes, bornes, défauts), écriture des groupes, requête de session (JSON, version), verrou et lecture seule, dossier utilisateur, lancement des moteurs Godot et Unreal, partie lancée, commandes copiées, contenu hors moteur, réglage au volant.
- **Pause** (`PauseScenarios`, « pause : ») : arbitre (raisons `Editing`, `Replay`, `User` dans tous les ordres), couple nul en `Paused` et `Resuming` avec gain repartant de 0 et 0 octet par `Tick`, reprise avec décompte de 3 s en conduite et immédiate en rejeu, Échap (jamais aux liaisons).
- **Contrôles** (`ControlsHostScenarios`, « contrôles : ») : capture (Échap, périphérique débranché), calibration du volant en 3 points, conflit, profils, test d’effet, suspension par un autre moteur, télémétrie FFB (points publiés avec le HUD actif seulement), `ffb.gain` suivant le profil actif. `CommandMappingScenarios` (« commandes hors client ») : commande de conduite et réglages du véhicule construits hors du client. `InputFrontierScenarios` : caméra libre, clavier de l’hôte (62 éléments) et touches du rejeu. `PilotLoopScenarios` : priorités et équivalence des axes rapides, retards des axes mesurés seuls.
- **Hôte** : `GameHostScenarios` (`Create`, `Start`, 120 `Tick`, zéro allocation, `Dispose` sans thread, empreinte au bit contre `SessionComposer`) ; `FrameViewScenarios` (tailles, ordre des roues, version, zéro allocation) ; `SnapshotScenarios` (instantané `SaveState`/`LoadState` : aller-retour au bit après un choc, 1 000 pas, piste et chrono, session avec deux adversaires, tous les champs, zéro allocation) ; `SimulationFaultScenarios` (NaN injecté : retour de force nul en moins de 35 ms, événement `SimulationFault` et `Health.Faulted` à l’hôte) ; `PasLegerScenarios` (pas léger identique au bit à `Step` à 400, 1 000 et 2 000 Hz, joueur et adversaires) ; `SolverContractScenarios` (mesures de roue et couple de direction publiés par le solveur natif) ; `JsonContextScenarios` (configuration, empreintes des véhicules, surfaces et spéciales identiques avec le JSON généré).
- **Adversaires** : `AdversairesScenarios` (solo identique, voitures indépendantes à 200 m, eau avancée par le seul solveur du joueur, grille IA de 5 adversaires sur 60 s, coût par voiture et charge à 31 adversaires sans seuil) ; `ParallelismeScenarios` (31 adversaires identiques au bit à la série, 0 octet par lot, défaillance au plus petit indice, portée d’accès de la gomme et de l’eau).
- **Client et contenu** : `FrontendContentScenarios` (catalogues de véhicules et de spéciales), `FrontendSettingsScenarios` (aller-retour JSON des réglages, fichier absent ou corrompu ramené aux défauts, bornes), `EngineCoordinatesScenarios` (repères Godot, Unreal et Unity : positions, rotations, aller-retour).
- **Frontière** (préfixe « frontière : », [`FrontiereScenarios`](FrontiereScenarios.cs) pour les règles d’accès : aucun jeton interdit dans le client, « client image seule », « launcher », références de projet ; `FrontiereSurfaceScenarios` pour la surface publique de l’hôte) : une équivalence par famille de données entre la valeur lue à la frontière et celle du solveur ou de la session, sur 200 à 1 200 images : `FrontiereCaisseScenarios`, `FrontiereCameraScenarios`, `FrontiereChargementScenarios` (véhicule), `FrontiereChargementPisteScenarios`, `FrontiereConfigurationScenarios`, `FrontiereDegatsScenarios`, `FrontiereEntreesScenarios`, `FrontiereGommeScenarios`, `FrontiereMeteoScenarios`, `FrontierePneusScenarios`, `FrontiereReglagesScenarios`, `FrontiereRejeuScenarios`, `FrontiereSimulationsScenarios`, `FrontiereTableauScenarios`.
- **Registre des clients** ([`ClientRegistry`](ClientRegistry.cs)) : « champs consommés (<client>) », « dégâts lus par tous les clients » et « vocabulaire : tous les clients » parcourent ses entrées par leur lecteur ([`ClientReaders`](ClientReaders.cs)) ; champs en attente dans `NotRead`.
- **Architecture** (`ArchitectureScenarios`) : contenu hors de `src`, dépendances des projets, code natif, types internes, taille des fichiers, conversions de repère, un seul appelant de `SetPaused`.
### Commandes, présentation et habitacle

- **Calage moteur** (`EngineStallScenarios.BrakedWithClutchReleased`) : Porsche freinée au point mort, embrayage relâché, sans gaz : `EngineStopped`, régime sous 25 tr/min dès 0,5 s. Fixe le comportement affiché par le HUD.
- **Présentation** (`PresentationScenarios`) : interpolation entre publications espacées de quatre pas, rejet d’un état plus ancien, reset au changement d’essai (`AttemptChange`), plat de pneu repris sans interpolation.
- **Déformations de pneus** (`TireDeformationScenarios`) :
  - `SolverPublishes` (Porsche) : radial égal à `TireDeflectionMeters` à 1e-6 ; virage à 25 m/s, AVD plus écrasé qu’AVG ; vibreur de 30 mm à 150 km/h. Mesures : latéral AVD +3,6 mm, pic radial AVG 15,4 mm contre 11,3 mm statique, `k_y` effectif ≈ 618 kN/m.
  - `BrushEstimator` : déport borné à ±0,05 m, inclinaison à ±0,3 rad, entrées NaN → sorties finies.
  - `Visualizer` et `HudProfile` : bornes (±M, 0,2 rad), lissage à 63 % à dt égal à la constante de temps.
  - `Configuration` : clés inconnues de `visual.tireDeformation` rejetées.
- **Boucle temps réel** (`RealtimeLoopScenarios`) : `ResetAndStop` masque les anciennes publications et arrête le thread ; `TimeScaleKeepsStepsAndResults` : x0,25 avance de moins de la moitié de x1, l’état au pas N est identique au bit près ; échelle bornée entre 0,05 et 8.
- **Spéciale** (`StageScenarios`, `StageReplayScenarios`) : franchissements, reset conservant le meilleur temps, corridor et ordre des portes ; le rejeu donne les mêmes publications quelle que soit la cadence de lecture.
- **Commandes** (`DrivingScenarios`) : rampes clavier, marche arrière au 88e pas, délai de 136 pas ; plage de rotation de la base (une base à 1440° suit les butées de chaque véhicule, dont un angle de 0,68 rad au-delà des limites codées en dur de 0,52 et 0,62 rad ; 360° donne 180° au volant) ; boîtes séquentielle, en H et à convertisseur.
- **Pilote et habitacle** : tête du pilote (`DriverBodyScenarios`) : avance et pique au freinage (2 à 10 cm), recule à l’accélération, déplacement borné à 12 cm ; filet de vitre gonflé de 0,5 à 0,9 cm en virage.
- **Rétroviseur central** (`CenterMirrorMode`) : défaut `mirror` ; `camera` lu ; `Mirror`, `screen`, `mirrors` et `camera ` rejetés en citant `visual.centerMirrorMode`.
- **Peluche** (`KeychainScenarios`) : fil vertical au repos ; ≈ 56° en virage à 1,5 g, ≈ 45° en freinage à 1 g ; période ≈ 2π√(L/g) à ±5 % ; jamais de traversée du pare-brise. `visual.keychain` absent ou `model` absent : pas de peluche.

## Essuie-glaces, pare-brise et pluie

- **Moteur et tringlerie** (`WiperSystemScenarios.MotorAndLinkage`) : cycle nominal à ≤ 2 % à 400, 800, 1 000 et 4 000 Hz ; plus lent sous frottement ×1,6, plus rapide sans frottement (ressort affaibli, balai décollé) ; `Off` en milieu de cycle → retour au parking, un seul événement `Park` ; 4 balais admis, 5 refusés.
- **Frottement** (`WiperSystemScenarios.Friction`) : annulé à 252 km/h quand la portance dépasse la précharge, présent à 36 km/h ; aucune allocation par pas.
- **Moteur, session et manifeste** (`MotorData`, `Session`, `Manifest`) : rotor à vide à 3 000 tr/min ; même flux de commandes à 400 et 4 000 Hz donne le même mouvement ; ancienne forme `visual.nodes.wiper` rejetée.
- **Lame aérodynamique** (`WiperScenarios`) : immobile à l’arrêt ; aucun soulèvement jusqu’à 340 km/h, contact seulement allégé avec la vitesse. `tools/godot/verify_wiper.gd` contrôle la résolution du balai de la Porsche.
- **Pare-brise mouillé** (`WindscreenScenarios.Verify`) : à 20 mm/h à l’arrêt, les balais arrêtés dépassent 0,8 de couverture après 60 s ; décrochage au-delà de 25 m/s ; couple moyen ≤ 70 % du sec ; 0 octet par pas.
- **Gouttes** (`WindscreenScenarios.VerifyDrops`) : à l’arrêt, les grosses gouttes descendent et les petites restent ; freinage à 1 g, descente plus de 3 fois celle à l’arrêt ; virage à 1,5 g, glissement latéral > 0,1 m/s.
- **Eau poussée** (`WindscreenScenarios.VerifyBlades`) : charge de la lame > 0,3 à mi-course aller, < 0,05 au retour ; bords < 0,05 après 30 s sans balayage.
- **Gerbe** (`SprayPlumeScenarios`) : bouffées et concentration, déterminisme et zéro allocation, effet sur le pare-brise, publication des adversaires. `WindscreenDropScenarios` : adhérence, gravité, balai et budget des gouttes du pare-brise simulé, gerbe reçue.
- **Audio** : pluie (`RainAudioScenarios`) muette au sec, croissante avec l’intensité (10, 50, 100), impacts du toit absents en vue extérieure, 0 octet par bloc ; balais (`WiperAudioScenarios`) bornés et finis sous entrées NaN, sifflement à vitesse du rotor × dents, clac de parking.

## IA : pilote virtuel

Contrôles du module [`RacingGame.AI`](../RacingGame.AI/README.md), dans [`AiDriverScenarios`](AiDriverScenarios.cs). Les circuits de test viennent de [`SyntheticStage`](SyntheticStage.cs) (ovale de 1 165 m, spéciale en ligne avec une chicane), chargés par le vrai lecteur de package. Les circuits livrés sont `sebring`, `daytona`, `long_beach` et `road_atlanta` ; seul Sebring a des contrôles d’IA propres.

- **Couloir** (`VerifyCorridors`) : ovale en boucle, limites à ±6 m (±0,6 m), pente nulle ; le gravier ne borne l’axe que hors de `DrivableMaterials`.
- **Profil et tours** (`VerifyProfile`, `VerifyLaps`) : chaque package boucle l’ovale en 4 portes, à moins de 3 m de la ligne ; deux tours identiques donnent le même chrono ; rythme à 70 % au moins 3 % plus lent qu’à 85 % ; Porsche alourdie de 30 % au moins 2 % plus lente.
- **Braquage** (`VerifySteeringSmoothness`) : plus grand saut < 0,05 rad par pas, écart quadratique < 0,005 (mesuré 0,008 et 0,001).
- **Sebring** (`VerifySebring`, `--stage sebring`) : 4 portes, à moins de 5 m de l’axe ; temps affiché sans seuil absolu (≈ 159 s pour un profil théorique de ≈ 153 s). Plat de pneu en fin de tour ≤ 0,05 mm (mesuré 0,012 mm).
- **Braquage à Sebring** (`VerifySebringSteering`) : aucun saut au-delà de `MaxWheelRateRadPerSec` (16 rad/s, soit 0,04 rad par pas) ; moins de 0,5 % des pas à cette limite (mesuré 0,12 %).
- **Limites de piste** (`VerifyLimitsAndScale`) : demi-largeur de voiture de 0,97 m ; Strict n’autorise que l’asphalte ; ovale borné à ±5,03 m en Strict et ±6 m en Free.

**Mode chrono optimal** ([`OptimalLapScenarios`](OptimalLapScenarios.cs)). Les seuils sont bien en dessous des mesures (Porsche : ovale 8,7 %, spéciale en ligne 4,8 %).

- **Ligne au chrono** (`VerifyLineOptimizer`) : la ligne raccourcit le tour théorique, reste dans le couloir, pente sous 0,25 m/m.
- **Ovale** (`VerifyStage`) : tour valide, au moins 4 % plus rapide que le régulier (mesuré 8,7 %), aucun tour sous 90 % de la référence quasi-statique ; le régulier lancé après échauffement est plus rapide (30,51 s contre 31,60 s à froid).
- **Spéciale en ligne** (`VerifyStage`) : gain d’au moins 2 % (mesuré 4,8 %).
- **Déterminisme et budget** (`VerifyDeterminismAndBudget`) : résultat identique en parallèle et en séquentiel ; `MaxIterations = 0` rend le tour régulier ; durée épuisée (0,001 s) : repli, arrêt « time ».
- **Limites strictes** (`VerifyStrictLimits`) : sur route étroite (±3,5 m), Strict rétrécit le couloir à ±2,53 m ; le centre ne dépasse pas la borne plus 0,25 m.
- **Fichiers de tour optimal** (`TourOptimalScenarios.VerifyUpToDate`) : empreinte vérifiée pour les fichiers existants des autres circuits que Sebring.

**Export vers l'optimiseur** ([`MltpExport`](MltpExport.cs), [`MltpIdentificationRuns`](MltpIdentificationRuns.cs), [`MltpExportScenarios`](MltpExportScenarios.cs)). `--export-mltp --vehicle <id> --stage <id> [--out <dossier>]` écrit `<dossier>/track.json`, `vehicle.json`, `ident.json` dans `artifacts/optimal/<stage>/<véhicule>/` (contrat d'export supprimé du dépôt, historique git : 1984b461) ; ≈ 16 s. Les pneus montent en charge sur un huit (R 40 m, 24 m/s) jusqu'à se stabiliser (≈ 35 °C : la gomme du solveur n'atteint pas son plage optimale en circuit), puis arrêt, accélération et freinage pleins, plateaux d'appui, et un skidpad par vitesse (volant à 0,5 °/s).
- **Piste** : un nœud par nœud du couloir Curbs, courbure intégrée ±2π à 1 % près sur Sebring, `left > right`.
- **Identification** : appui croissant avec v², maximum de Fy/Fz par essieu au skidpad, g-g-v égal à `MeasureEnvelope` à 2 %.

## Déterminisme et preuve

À commit et SDK identiques, chaque contrôle bloquant doit rendre le même verdict et la même empreinte quels que soient la charge, le nombre de processus, l'ordre et la culture. L'empreinte couvre le verdict, le message et la sortie, hors lignes `~`, séparateurs de nombres et place du signe `%` (propre à la culture d'affichage).

```powershell
./tools/headless-proof.ps1                                  # toutes les passes
./tools/headless-proof.ps1 -Quick                           # repos1, repos2, charge, melange
./tools/headless-proof.ps1 -Jobs 8 -Burners 6 -BelowNormal  # machine partagée
```

Passes : `repos1` à `repos5`, `charge` (brûleurs CPU, un par processeur logique ou `-Burners`), `affinite2` (2 processeurs logiques), `jobs1`, `fr`, `tr`, `inverse`, `melange`, `isa` (AVX-512, AVX2 et FMA désactivés). Résultats dans `artifacts/headless-proof/<date-heure>/` ; code de retour 1 si une passe hors `isa` a un écart.

Deux conditions sont vérifiées par la suite elle-même ([`ProofInvarianceScenarios`](ProofInvarianceScenarios.cs)) :

- **GC concurrente désactivée** (`ConcurrentGarbageCollection` du projet) : une collecte de fond pouvait ajouter jusqu'à un quantum d'allocation (~8 Ko) à la mesure d'un fil qui n'alloue rien, donc faire échouer un contrôle « zéro allocation » selon la charge. Le lanceur la réactive pour les contrôles du banc, qui mesurent le temps réel avec la GC du jeu.
- **Empreinte indépendante de la culture** : un tableau de valeurs s'affiche composante par composante (`Vector4.ToString` sépare ses composantes selon la culture).

### Résultats de la preuve

Ryzen 7 5700X (16 processeurs logiques), Windows 11, SDK 10.0.404, `RG_JOBS=8`, priorité inférieure à la normale, d'autres travaux lourds en cours : les durées ne sont pas concluantes. 428 contrôles réussis et 7 échecs préexistants, les mêmes à chaque passe.

| Passe | Contrôles | Durée | Écarts à `repos1` |
|---|---|---|---|
| `repos1` à `repos5` | 435 | 218 à 309 s | 0 |
| `charge` (6 brûleurs) | 435 | 424 s | 0 |
| `affinite2` | 435 | 1 395 s | 0 |
| ordre mélangé (graine 373978165) et `tr-TR`, 6 processus | 435 | 289 s | 0 |
| `jobs1` (avant les corrections du tableau ci-dessous) | 433 | 1 587 s | 0 |
| `inverse` (avant) | 433 | 253 s | 0 |
| `isa` (avant) | 433 | 276 s | 55, expliqués plus bas |

Écarts trouvés puis corrigés : « vibrations des roues dans l’habitacle » (`FAIL` d'allocation dans 2 des 13 premières passes, GC concurrente), « Dégâts : roues faussées… » (`fr` et `tr`), 16 autres contrôles en `tr-TR` (signe `%`). Après correction, `jobs1`, `inverse`, `isa` et une passe `fr-FR` complète n'ont pas été relancées ; les 20 contrôles concernés ont été comparés en cultures invariante, `tr-TR` et `fr-FR` (0 écart).

### Non prouvé entre machines

La preuve tourne sur une seule machine. Ce qui peut changer sur un autre processeur ou système :

- **`float.Lerp` et `Vector2/3/4.Lerp`** (environ 100 appels en production : aérodynamique, pneus, moyeux, interpolation) : le runtime les calcule avec un multiplier-ajouter fusionné si le processeur a FMA, en deux arrondis sinon. C'est la cause de 54 des 55 écarts de la passe `isa`, dont les trois « Empreinte du solveur » en `FAIL`. Vérifié sur une copie des sources où ces appels deviennent `MathF.FusedMultiplyAdd(a, 1 - t, b * t)` (au bit près identique ici) : les 55 contrôles relancés sans AVX2 retrouvent les empreintes de référence, sauf celui du point suivant. Correction non appliquée. Sans FMA, les empreintes du solveur diffèrent donc ; les processeurs x64 avec AVX2 l'ont.
- **Largeur de `Vector<float>`** (8 avec AVX2, 4 sans) : `TrackWaterState.ComputeFlux` somme l'eau évaporée par voies, l'ordre des additions suit la largeur. Seul le bilan de masse change (« eau sur la piste : bilan de masse… », écart relatif au dernier chiffre affiché) ; profondeurs et flux sont identiques. La quantification de `TrackRubberState` est élément par élément : aucun écart.
- **Fonctions transcendantes** de `MathF` et `Math` : fournies par la bibliothèque C du système, qui choisit une variante selon le processeur ; les variables `DOTNET_Enable*` ne l'atteignent pas. Un autre système peut différer au dernier bit.
- **JIT à niveaux** : sans effet connu sur les valeurs flottantes, mais `SaveState` copie les octets de remplissage de `DriverInputs` (dernière commande) tels quels : leur contenu varie selon le niveau de compilation, donc deux sauvegardes d'états identiques peuvent différer de quelques octets sous charge (observé sur « parc : grille mixte quatre voitures », qui ne compte que les écarts hors de ce bruit ; la correction reste à faire à la source) ; une mesure d'allocation faite avant la recompilation d'une méthode peut en différer (non observé dans les passes).
- Autre architecture (ARM64), autre système, autre runtime ou SDK : non essayés.

### Seconde machine

Même commit et même `dotnet --version`. Sur la machine A, `./tools/headless-proof.ps1 -Passes repos1` ; copier `repos1.tsv` sur la machine B, y lancer la même commande, puis :

```powershell
./tools/compare-headless.ps1 -Reference <tsv de A> -Candidate <tsv de B>
```

## Empreinte du solveur au bit près

[`SolverFingerprintScenarios`](SolverFingerprintScenarios.cs) protège les refactorisations du solveur. Pour chaque véhicule et chaque fréquence (400 et 1 000 Hz), dix manœuvres scriptées tournent sur asphalte plat. À chaque pas, un SHA-256 incrémental absorbe les bits de `VehicleFrame` et de `PhysicsTelemetry`, dans un ordre de champs écrit à la main. Un champ ajouté à ces types doit aussi entrer dans le hachage, puis la référence être régénérée.

- **Manœuvres** : départ et passages (16 s), rétrogradage et ABS (15 s), antipatinage (12 s), virage à la limite (22 s), aéro à haute vitesse (28 s), limiteur de stand à 80 km/h (12 s), consommation (40 s), barrière à 45 m (8 s), calage (9 s), `choc-frontal-degats` (60 km/h sur une barrière à 4 m, 4 s).
- **Octets alloués** : une seconde passe mesure les octets après 400 pas ; échec au-delà de la référence (0 aujourd’hui).
- **Commandes** : `RG_ONLY="Empreinte"`. `--update-fingerprints` réécrit `fingerprints/solver-m1.json` : réservé aux changements de comportement voulus, jamais à une refactorisation.
- **Révision** : `physicsModelRevision` (schéma 2) de `solver-m1.json` doit égaler `PhysicsModelRevision.Current` ; une empreinte qui change sans incrément échoue. `SolverRevision.Current` (11) n'est pas liée à cette empreinte.
- **Limite** : l’empreinte dépend du runtime .NET et du processeur ; comparer sur la même machine avec `git stash`.

## Composants physiques : caractérisation et pont bloqué

- **Caractérisation** : [`ComponentCharacterizationScenarios`](ComponentCharacterizationScenarios.cs) compare `fingerprints/composants-m1.json` (7 variantes en mémoire de la 992 GT3 R, à 1 000 Hz) : branches de suspension, anti-roulis, cinématique, essieu rigide non couvertes par les quatre voitures. Référence enregistrée une seule fois avant l'extraction des composants (plan 121), jamais régénérée. Commande : `RG_ONLY="caractérisation des composants"`.
- **`--update-characterization`** : réécrit `composants-m1.json`. Réservé à la création de la référence ; une refactorisation qui la modifie est une régression. Faire tourner avec `RG_JOBS=1`.
- **Pont bloqué** (`SpoolDifferentialScenarios`, enregistré dans `Registres/RubberSurfaceChecks.cs`) : `pont bloque : formule`, `pont bloque : manifeste`, `pont bloque : virage a rayon constant`. Le virage à rayon constant vérifie que le pont impose Δω' = 0 (0,000 rad/s) contre 1,909 rad/s pour le différentiel ouvert à 1 000 Hz.
- **Commandes** : `RG_ONLY="pont bloque"`.

## Dégâts

[`DamageScenarios`](DamageScenarios.cs) couvre le système décrit dans [`docs/degats.md`](../../docs/degats.md). Itération : `RG_ONLY="Dégâts"`.

- **Configuration** (`PorscheSpecs`, `AutomaticZone`, `NoSection`, `ReplayMode`) : chaîne de configuration, zone automatique, manifeste sans section, mode du rejeu.
- **Chocs frontaux** (`FrontalImpacts`) : à 5, 30, 60 et 100 km/h, aucun écrasement à 5 km/h, borné par zone ; énergie dissipée inférieure à l’énergie cinétique.
- **Glissade et coin** (`SlideAndCorner`) : glissade de 2 s à 60 km/h et 5°, écrasement inférieur au quart du choc perpendiculaire ; coin avant gauche, zone `FrontLeft` majoritaire.
- **Modes** (`ModesAndAllocation`) : `VisualOnly` et `Full` identiques à `Off` au bit près ; 0 octet par pas en `Full`.
- **Roues et direction** (`WheelsAndSteering`) : frottement à 40 km/h modifie pincement et carrossage ; roue cassée à 100 km/h ; fuite lente.
- **Calibration** (`PorscheCalibration`) : tour propre de Sebring en `Full` mesuré sans verdict (seuils d'origine, à recalibrer), ancienne marge 1,5 sur les seuils, atterrissage de 15 cm, écrasement à 60 km/h entre 0,20 et 0,45 m ; même test pour la Mercedes.
- **Chocs successifs** (`SuccessiveFrontalImpacts`) : le second contact est plus tardif et plus loin.
- **Aéro, refroidissement, moteur** (`AeroCoolingEngine`) : appui avant réduit, eau plus chaude sur 60 s à 100 km/h, seuils moteur, `engineDamage01`.
- **Tableau de bord** (`WarningAudioSetting`) : `damageWarning` (cinq causes, seuil, `Off`) et force audio par énergie.

`--damage-report` affiche ces mesures. Les chocs partent d’une barrière droite infinie (`StraightBarrier`) sur sol plat.

## Replay : enregistrer et rejouer des commandes

Contrôles du noyau [`RacingGame.Session.Replay`](../RacingGame.Session/Replay) ([format](../../docs/replay.md)), dans [`ReplayScenarios`](ReplayScenarios.cs). Un replay ne contient que les commandes et l’état initial ; le rejeu re-simule dans une session neuve. `RG_ONLY="Replay"`.

- **Aller-retour** (`RoundTrip`) : 6 000 commandes aléatoires (NaN, -0, infinis compris) relues identiques champ par champ ; un garde-fou échoue si `DriverInputs` gagne un champ non codé.
- **Taille** (`SizeBound`) : moins de 4 Mo pour 160 000 pas ; ≈ 0,94 Mo pour des signaux lisses, ≈ 2,78 Mo au pire cas.
- **Transparence** (`RecorderIsTransparent`) : 3 000 publications identiques avec et sans enregistreur.
- **Tour re-simulé** (`DeterministicLap`) : tour d’ovale par l’IA à 85 %, égalité exacte sur ≈ 13 900 pas, sans tolérance ; ≈ 53 Ko.
- **Fichiers invalides** (`InvalidFiles`) : `InvalidDataException` à chaque troncature, signature fausse, versions 0, 4, 999 et 65535, versions 1 et 2 (le message demande de régénérer), octet altéré, comptes incohérents.
- **Compatibilité** (`Compatibility`) : `Exact` ; `Refus` pour un autre véhicule, circuit, fréquence ou révision du solveur ; `Avertissement` pour une empreinte de véhicule ou de circuit différente ou non vérifiable.
- **Enregistrement du joueur** (`RecordingScenarios`, « enregistrement : ») : l’hôte écrit sous `replays/` un essai de plus de 0,5 s (seuil abaissé pour le contrôle) et le recharge avec un verdict `Exact` ; réserve vide ; tour du joueur rejoué à l’identique ; zéro allocation par pas.

Options du lanceur, sans lancer la suite :

- `--ai-lap <véhicule> --stage <id> --record <fichier.rgreplay>` : l’IA à 85 % conduit un tour et le replay est écrit. Exemple : `--ai-lap 2024_porsche_992_gt3_r --stage sebring --record artifacts/replay/sebring.rgreplay` (≈ 300 Ko pour 157 s).
- `--ai-mode optimal` (avec `--ai-lap`) : enregistre le tour du chrono optimal ([`docs/replay.md`](../../docs/replay.md)), ≈ 515 Ko pour 265 s.
- `--replay-info <fichier>` : en-tête, véhicule, circuit, empreintes, paramètres, état initial, résultat.

## Tableau de bord, systèmes et delta chrono

`DashboardScenarios` couvre les LED, les packages de la Porsche, de la Mercedes et de la 992 Cup (écran `gt3`), les signaux du solveur, le point de passage, le carburant, la température moteur, le delta chrono, le signal `rainLight` et les seuils d’état de piste et de tendance de pluie du HUD ; `CockpitScenarios`, les niveaux d’ABS et d’antipatinage, les cartographies, la répartition de freinage, les commandes et réglages par véhicule et la 992 Cup sans aides.

- **LED** (`DashboardLightsEngine`) : seuils relatifs à `upshiftRpm`, hystérésis (aucun scintillement à ±30 tr/min), clignotement à 8 Hz, maintien ABS de 0,2 s, tout éteint contact coupé.
- **Mercedes** (`AmgPackage`) : écran Bosch décrit en JSON, chrono, 10 LED `Led_00…09`, barre verte puis rouge puis bleue.
- **Porsche** : 17 LED dans l’ordre de la carte ; écran `DISPLAY_243` à trois pages (RACE 1, RACE 2, QUAL). `tools/godot/verify_dashboard_display.gd` et `tools/godot/verify_dashboard_leds.gd` complètent.
- **Signaux et point de passage** : la frame porte ses signaux ; ABS et TC restent actifs après le pas qui les déclenche ; le point de passage optimal (`UpshiftRpmCalculator`) égale le croisement des poussées.
- **Limiteur de stand** : 60 km/h stabilisé sans oscillation à pleine charge, retour de puissance progressif.
- **Carburant** (`DashboardScenarios.Fuel` ; masses : `FuelScenarios`, section « Véhicules ») : demi-plein par défaut ; `lowFuel` et `fuelFraction` (`ToVehicleSpecs(fuelLoadKg: 5.5f)`) ; la masse suit le carburant à 0,25 kg près.
- **Température moteur** : service au ralenti, montée à froid monotone, alarmes eau et huile.
- **Delta chrono** (`StageTiming`) : pas de delta sans référence ; la référence devient la meilleure course.
- **Modulateur ABS** (`AbsModulatorScenarios`, Porsche) : niveau 8 à au moins 4 cycles/s, pression avant repassant au-dessus de 0,9 et sous 0,7 à chaque cycle, sans blocage ≥ 0,08 s ; cycles/s croissants avec le niveau (7,4 / 17,7 / 33,8 pour 2 / 8 / 12) et profondeur décroissante (0,53 / 0,41 / 0,36). Écart 400/4 000 Hz de 11 % (tolérance 15 %).
- **Réglages du cockpit** : cartographie de pédale (niveau 10 en S, moins de couple à 25 % de pédale), cartographies moteur (couple 0,80 et 0,94 à 5 000 tr/min), répartition de freinage (+6 points avance le blocage de l’avant), douze actions numériques (`ControlCatalog`).

## Audio FMOD Studio

Sans FMOD (`StudioAudioScenarios`) : `StudioAudioMapper` borne `rpms` (20 000 ext, 15 000 int) et les vitesses (350 et 500 km/h) ; le rupteur déclenche `limiter` ; `GearShift` produit un one-shot `_ext` ou `_int` selon la vue ; le glissement ne démarre `skid` qu’au-dessus du seuil. Le bloc `audio` de la Porsche déclare la banque, onze rôles, `studioCabinVibrationGain` 6 et trois résonances ; sans bloc `audio`, pas de banque.

`StudioAudioScenarios.VerifyPackages` contrôle pour chaque package ses deux Master banks, les onze rôles de `studioEvents` et un fichier réel (pas un pointeur Git LFS non tiré). Chargement réel : `tools/fmod_bank_inspect --instances`.

## Support de caméra capot

`HoodMountScenarios` couvre `HoodMountDynamics` et `HoodMountSampler` : réponse et signes du tangage, du roulis et du ressaut, bras de levier, moyenne sur 1/60 s d'une excitation à 300 Hz (< 1 % de l'amplitude), robustesse (valeurs non finies, remise à zéro), **égalité au bit** de la physique avec et sans `visual.hoodCamera.mount`. `CameraRigScenarios.VerifyHoodMount` vérifie la pose appliquée (inclinaison, FOV du manifeste). `FrontiereClientScenarios` contrôle la publication à la frontière client, `CabinVibrationScenarios.HoodMountCurb` le vibreur d'Imola.

## Vibrations des roues dans l’habitacle

`CabinVibrationScenarios` couvre, avec un producteur cadencé par lots de 1 ms et des blocs audio de 10 ms à 48 kHz :

- **Rééchantillonnage** : sinus de 100 Hz à 1 000 et 4 000 Hz, sinus de 60 Hz à 400 Hz ; fréquence de sortie à ±2 %, pic parasite sous −40 dB (mesuré −57 dB, −42 dB à 400 Hz, où l’image du rééchantillonneur tombe à 340 Hz).
- **Partie lente** à 400, 1 000 et 4 000 Hz : force constante (sortie < 0,01 N), rampe de 750 N/s, sinus de 1 kN à 1 Hz (sortie < 10 N, soit ≈ 6,6 N de pente et ≈ 3 N de sinus).
- **File physique** (`RealtimePhysicsLoop`) : un élément par pas, sans trou ; le décollage d’une roue chargée de 3 kN ne dépasse pas 15 % du saut brut.
- **Vue et passe-bas** : vue extérieure muette sans `exteriorGain` ; le passe-bas réduit d’au moins 10 dB le rapport 400/60 Hz (mesuré 0,40 → 0,056) ; gain 0 donne exactement 0.
- **Robustesse** : débordement compté (12 abandons, aucune exception), **aucune allocation** sur 20 s.
- **Configuration** : `audio.cabinVibration` de la Porsche lu comme le jeu ; 17 valeurs hors plage refusées avec « cabinVibration » dans le message.
- **Sebring** (`CabinVibrationScenarios.Curb`) : vibreur rapide franchi à 22 et 45 m/s ; force de 7 et 14 kN ; pic ≥ 0,1 à 22 m/s.
- **Physique réelle** : Porsche à 150 km/h. Asphalte lisse : force nulle. Bosse de 30 mm (`BumpScenarios.BumpTrack`) : pic de 5 kN ; l’impact arrière suit l’avant après empattement ÷ vitesse (24 pas pour 24,1), à 1 pas près.

Le signal est `SuspensionForceNewtons`. Pour la Porsche, la rugosité agit sur la charge normale, pas sur cette force : le grain de l’asphalte ne s’entend que par le mouvement réel de la suspension. `RG_ONLY="vibrations des roues"`.

## Couple de direction et retour de force

- **Volant lâché** : `RG_DEBUG_WHEEL=1` ou `2` affiche la dynamique.
- **Trace** : `--ffb-trace <fichier>` écrit un échantillon par pas (400 Hz) ; `--trace-decimation N` n’en garde qu’un sur N (N = 10 à 4 000 Hz). Colonnes : scénario, essai, pas, temps, validité, couple brut et moments de pivot gauche et droit, commandes (volant, accélérateur, frein, embrayage, frein à main, rapport), état de la voiture (vitesses, lacet, accélération latérale, rayon, direction réelle, position), `lateral_nm`, `vertical_nm`, `longitudinal_nm`, puis, pour chaque roue (`fl`, `fr`, `rl`, `rr`), contact, surface, charge, efforts, glissements, utilisation de l’adhérence, `mz`, `pivot`, chasse, torsion statique, composantes du pivot et rapport roue-colonne. Une ligne de pas zéro (non valide) ouvre chaque essai.
- **Benchmarks** : `--ffb-benchmark cpu` (30 000 pas à 400 Hz après 10 000 pas de chauffe, coût par pas et par lot de 4 pas contre le budget de 1 ms) ; `--ffb-benchmark realtime` (cadence, retard de réveil, rattrapages, lots abandonnés, délai publication → envoi).
- **Rejeu de trace** : `--ffb-replay <trace.csv> <traitement.csv>` repasse une trace par le processeur du jeu (`FfbReplay`) ; options `--gain` (0 à 100, défaut 100), `--filter-hz`, `--limit-percent`, `--reference-nm`, `--nominal-gain`, `--sign` et `--gain-ramp-ms`.

Depuis la racine ; utiliser de nouveaux noms de fichiers CSV à chaque export :

```powershell
New-Item -ItemType Directory -Force artifacts | Out-Null
dotnet run --project src/RacingGame.Physics.Headless -c Release -- --ffb-trace artifacts/ffb-physique.csv
dotnet run --project src/RacingGame.Physics.Headless -c Release -- --ffb-replay artifacts/ffb-physique.csv artifacts/ffb-35.csv --gain 35
dotnet run --project src/RacingGame.Physics.Headless -c Release -- --ffb-benchmark cpu
```

Architecture, réglages et bilan : [force-feedback.md](../../docs/force-feedback.md).

## Retour de force : physique pure

Porsche 992, asphalte sec et mouillé ; les scénarios sont les méthodes de `FfbPhysicsScenarios`, classe partielle répartie sur plusieurs fichiers `Ffb*Scenarios.cs`.

- **Virage lent** (`ConstantRadius`) : cercle de 24 m à 11,5 m/s sur sec, 8,5 m/s sur mouillé ; la chasse pneumatique existe et baisse à la limite.
- **Écrêtage** (`FastCornerClipping`) : cercle de 80 m en 3e ; le couple demandé à la base (processeur par défaut, poids 0,19) reste sous 90 % du plafond de sécurité (12 N·m, soit 10,8 N·m). Mesure : 7,5 N·m pour 38,1 N·m physiques.
- **Sous-virage** (`UndersteerAnticipation`, cercle de 24 m) : sec, le couple baisse d’au moins 5 % au moins 150 ms avant le pic d’effort latéral (mesure 508 ms, 12,9 % de baisse au pic, maximum 1 850 ms avant ; la colonne vaut 75 à 99 % de son maximum au pic d’effort, la physique donnant 11 à 13 %), seuil tiré de la courbe Mz(α) ; mouillé, le couple culmine au moins 150 ms avant le pic et baisse d’au moins 1,5 % (mesure 588 ms, 2,8 %).
- **Décrochage arrière** (`RearBreakawayCue`) : au moins 50 ms après +1° de dérive, le couple bouge d’au moins 1 N·m vers le contre-braquage (mesure 2,4 N·m) ; le couple physique `T` tire dans le même sens (12,6 N·m).
- **Pureté** (`PurityReport`) : consigne = `NominalGain × T + SteeringSystemNm` à 1e-3 N·m (mesure 0,000) ; `LateralNm + VerticalNm + LongitudinalNm = T` à 1e-4 N·m (résidu 3,8e-6). Rapport : `artifacts/ffb-physique-pure/purete-rapport.txt`.
- **Curseurs** (`PuritySliders`) : chaque curseur donne la consigne linéaire attendue à 1e-3 N·m ; volant immobile avec couple nul, consigne nulle.
- **Longitudinal** (`LongitudinalPhysicalFelt`) : blocage et ABS niveau 8 à au moins 0,2 N·m RMS, avec une composante de 10 à 40 Hz concentrant au moins 10 % de l’énergie ; cohérence 400/4 000 Hz à 25 % (blocage) et 40 % (ABS). Mesures : 0,44 / 0,49 et 0,61 / 0,49 N·m.
- **Référence physique seule** (`PhysicsOnlyReferenceReport`) : allègement, rappel, blocage, ABS, vibreur, plat, volant lâché à 50, 150 et 243 km/h. Rapport : `artifacts/ffb-physique-pure/reference-rapport.txt` ; cibles dans [force-feedback.md](../../docs/force-feedback.md#référence-physique-seule).
- **Partition** (`TorquePartition`) : composantes verticale et longitudinale égales à la somme des moments de pivot × `WheelPerColumn`, à 1e-4 N·m (mesure 4e-6).
- **Alignement Mz(α)** (`AlignmentTorqueAB`) : Mz culmine avant le pic d’effort latéral (4,1° contre 7,0°, soit 86 % du pic, garde < 90 %) ; Mz du pneu avant suit la courbe d’un slick (pic à 0,45 de l’angle du pic d’effort, fourchette de référence 0,38 à 0,55) ; couple de colonne à 98 % du pic dans la bande de référence.
- **Contre-braquage spontané** (`SpontaneousCounterSteer`) : 300 ms après +1° de dérive arrière, la composante tire seule vers le contre-braquage (19,5 N·m physiques, 4,2 N·m au mélange contre 7,2 en A).
- **Freinage sans ABS** (`LongitudinalSlipVibration`) : sous 0,02 N·m sans frein (mesure 0,0095) ; au-delà de 22 % de glissement, plus qu’à 12 % (0,46 et 0,22 N·m).
- **Immobilité** (`CuesSilentAtStandstill`) : variation de `VerticalNm` et `LongitudinalNm` sous 0,05 N·m (mesure 0,0004).
- **Volant lâché** (`ReleasedWheelStability`, inertie 0,035 kg·m²) : après 5 s, moins de 0,03 rad et 0,3 rad/s (mesures 0,0016, 0,0025, 0,0033 rad). 250 km/h non atteint sur la piste plate (68 m/s en 150 s) : l’essai tourne à la vitesse atteinte.
- **Mécanique seule** (`ReleasedWheelMechanicsOnly`) : parts physiques et processeur à 0 ; seul `physics.steering.system` agit. Mesures : 0,0086, 0,0022, 0,0022 rad ; divergence à 150 et 243 km/h si le bloc est à 0.
- **Cohérence entre cadences** (`ComponentsAcrossRates`) : `LateralNm` à 5 % + 0,5 N·m, `VerticalNm` à 5 % + 0,5, écart type de `VerticalNm` à 25 % + 0,1, RMS longitudinal au freinage sans ABS à 20 % + 0,2.
- **Tour de Sebring** (`VerifyLap`, pic FFB affiché, à recalibrer) : aucun échantillon au-delà de 12 N·m (pic demandé 11,9 N·m pour 40,9 N·m physiques).
- **ABS ressenti** (`AbsFeltAtWheel`, `AbsPhysicalPathMeasurement`) : sur sec, niveau 8, `T` filtré ≈ 0,11 N·m RMS et composante longitudinale filtrée 0,17 ; au volant, niveau 8, au moins 0,05 N·m RMS (mesure 0,16) ; impulsions par seconde croissantes (7,6 / 18,0 / 31,7) ; niveau 0 à la moitié du niveau 8 au plus (mesure 0,004) ; voiture arrêtée à 10 % au plus (mesure 0,000) ; RMS à 800, 1 000 et 4 000 Hz à ±60 % (mesures 0,078 / 0,095 / 0,136 N·m).

## Traitement, profils et réglages

- **Volant lâché sans vibration entretenue** (`FfbStickSlipScenarios`, Porsche, Mercedes et 992 Cup) : boucle fermée à l’arrêt et à 100 km/h avec une base simulée (inertie 0,035 kg·m², codeur, retard d’envoi, filtre du joueur à 0, 10 et 25 Hz) ; le volant poussé de 0,03 rad doit se poser.
- **Fréquence FFB** (`FfbRateScenarios`) : `ForceFeedbackRate` (défaut, liste, rejets, fréquence effective, `FollowsBatches`), décimation à 360 Hz depuis 400 et 2 000 Hz, débordement de la file (36 lots sautés puis reprise), un lot par lecture avec télémétrie identique au bit près.
- **Processeur** (`FfbProcessorCatalogScenarios`) : processeur injecté (runtime simulé, profil, repli) ; processeur remplaçable (catalogue, repli, équivalence au bit).

- **Mélange par composante** (`FfbProcessingScenarios.Verify`) : à 1 partout, consigne égale à la somme exacte des composantes ; gains hors bornes refusés (`DetailGain` > 3, `SteeringSystemGain` > 2, lissage > 100 Hz). Échelon de 2 N·m : 0,54 / 2,00 / 4,92 N·m pour des gains de détails 0 / 1 / 3.
- **Profils et affectations** (`ControlsScenarios.Verify`) : capture malgré le bruit, courses inversées, frein à main proportionnel, identités ambiguës, dernier profil valide récupéré. Caméra libre (`FreeCameraRig`) : tangage ±89°, distance de 0,5 à 30 m, FOV de 20 à 100°.
- **Réglages par véhicule** (`VehicleSettingsScenarios.Verify`) : FOV de 10 à 100°, siège ±0,20 m / ±0,10 m / ±10°, rétroviseurs ±15° ; fichier corrompu récupéré depuis le `.bak` ; champs inconnus conservés.

## Cibles de calibrage et banc de limite

- Cibles : une bande par mesure dans `targets/<véhicule>.json` (`2024_porsche_992_gt3_r`, `mercedes_amg_gt3`, `porsche_992_gt3_cup`), schéma `targets/targets.schema.json` ; identifiant, groupe (`straight`, `dry`, `limit`, `aids`, `wet`, `qss`, `track`, `ffb`), bande, unité, confiance (`sourced`, `derived`, `validated`, `estimate`), source. Synthèse et références : `docs/calibration-references.md`. Aucune bande n'est codée dans les scénarios ; `CalibrationTargetScenarios` vérifie les fichiers (valides, uniques, sourcés) et exige chaque bande bloquante d'un groupe d'après les mesures du banc.
- `--calibrate <véhicule>` : ligne droite et freinage (E1-E6, D3-D5, ABS et antipatinage) ; `--calibrate-real <véhicule> --group <groupe>` : mesures d'un groupe de cibles (`dry`, `wet`, `qss`) comparées à leur bande ; `--wetness-ref-mm <0,001 à 10>` (avec `--calibrate-real` seulement) remplace la référence de mouillage de l'eau du banc. `HandlingBenchScenarios` (tenue de route : sous-virage à rayon et vitesse constants, échelon de braquage) et `WetCalibrationBenchScenarios` (banc mouillé) portent le contrôle `banc réel : <véhicule>`.
- `--limit <véhicule>` : banc de limite (`LimitBenchScenarios`), mesures L1-L12 (pneu isolé par essieu à 100 km/h, voiture en R 80 m) et F1-F2 (retour de force), chacune avec sa bande ; CSV dans `artifacts/calibrage-reel/<véhicule>_limit.csv` (à résumer par script). `--limit-wet <composé>` ajoute L1, L2, L6 et L7 du composé sur `TarmacWet`, sans bande ni CSV.
- Bancs du groupe motopropulseur (`PowertrainBench`, plan 112) : essais G1 à G6 (moteur seul, frottements, inertie, turbo, rapports, transmission à couple imposé), H (énergie hybride), B1 à B3 (frein froid, μ(T), refroidissement du disque) et D1 (assistance de direction, sans modèle : aucune mesure). Un contrôle par véhicule, sans assertion de voiture complète, une ligne par essai face à sa cible ; seule une mesure non finie échoue. Lancement : `RG_ONLY="calibrage groupe motopropulseur"` (les quatre voitures) ou `RG_ONLY="calibrage groupe motopropulseur : indycar_2026_road"` ; sortie résumée sur la console.
- Contrôle `Run` « retour de force : ligne droite et arrêt sans vibration… » : bruit du couple à la base avec un angle de volant quantifié, limites 0,15 et 0,5 N·m efficaces et crête.
- `--lap <véhicule>` (avec `--stage`, `LapDriver.Report`) : tour lancé du pilote (F3, colonne) ; plusieurs minutes, hors `Run`.
- **Variante du bloc `physicsModel` (A/B)** : `variants/<véhicule>.physicsmodel.json` (bloc `physicsModel`, copié au binaire). `RG_PHYSICS_MODEL=<fichier>` pose ce bloc sur la voiture de référence (Porsche 992 GT3 R) pour tout contrôle ou banc lancé dans le processus (`PhysicsModelVariant`) ; sans la variable, le bloc livré du manifeste. Mode chantier ouvert (marqueur) : les `ECART` de la variante se consignent dans le fichier de calibrage GT3 R supprimé du dépôt (historique git : 0a6d8488).

## Mode chantier

- Marqueur `fingerprints/chantier-calibrage.marker` (une ligne, commité) : présent, un chantier de calibrage est ouvert ; absent (cas actuel), `RunTuned` vaut `Run`. Ouvrir un chantier : créer le fichier. Fermer : donner une issue à chaque `ECART` (atteint, rattaché à une cible, réexprimé, supprimé), régénérer les références (`--update-fingerprints`, cibles), supprimer le fichier.
- `Run` : invariants (déterminisme, contrats, architecture, formules synthétiques), échec comme d'habitude. `RunTuned` : réglages (nombre littéral comparé à une mesure d'un manifeste livré, de `surfaces.json` ou d'Imola).
- Marqueur présent, un contrôle `RunTuned` en exception s'affiche `ECART [x s] nom: message`, compte dans `ECARTS : n` (fin de sortie) et ne change pas le code de retour ; marqueur absent, il se comporte comme `Run`.
- La décision est dans `TunedCheck` ; le contrôle `mode chantier : RunTuned rapporte sans échouer, Run échoue` l'exerce sur des actions factices.
- `tools/verify-quick.ps1` totalise `ECARTS : n` et écrit les libellés triés dans `artifacts/verification/ecarts.txt` ; `tools/verify.ps1` sans `-HeadlessOnly` refuse de démarrer tant que le marqueur existe.
- Les contrôles de réglage sont ceux lancés par `RunTuned` dans `Program.cs` ou `Registres/` (`RG_LIST=1` les affiche avec les autres).

## Calibration sur circuit : variables utiles

`--stage <circuit> --lap <véhicule>` accepte `LAP_QSS_ONLY=1` (s’arrête après le temps quasi-statique et affiche l’enveloppe tous les 20 km/h) et `LAP_DEBUG=<fichier.csv>`. Pour recaler sur une télémétrie MoTeC, voir le [guide de calibration](../../docs/vehicle-calibration.md#recalage-sur-télémétrie-motec-2026-11-24-et-2026-11-25).
