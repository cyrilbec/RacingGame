# Contrôles de RacingGame.Physics.Headless

Les contrôles unitaires et d'architecture ont migré vers `tests/` (paliers `unit` et `architecture`, voir `tests/README.md`) ; ce projet ne garde que la simulation, le natif, le bout en bout, le banc et les sondes de build. Sa suppression est au plan 3.

Les sections ci-dessous donnent les seuils et leur raison, les scénarios de référence et les traces produites. La suite complète est lancée par [`Program.cs`](Program.cs) ; le nom de la méthode permet de retrouver les assertions et les données d’essai.

Scénarios ciblés :

- `runtime DirectInput` ([`DirectInputRuntimeScenarios.VerifySimulatedLifecycle`](../../tests/RacingGame.Bench/Mesures/DirectInputRuntimeScenarios.cs), projet `tests/RacingGame.Bench`) : cadence 400 Hz du worker simulé, statut et arrêt du thread après `Dispose`, sans Godot ni périphérique.
- `glisse avant de se retourner` ([`RolloverScenarios`](RolloverScenarios.cs)) : cercle de 35 m à vitesse croissante sur sol plat (quatre voitures) et replay du joueur où l'IndyCar se retournait au virage 6 de Long Beach (`replays/`, commandes rejouées) ; inclinaison de caisse sous 12°.
- `composition de session` ([`SessionCompositionScenarios`](../../tests/RacingGame.EndToEnd.Tests/Session/SessionCompositionScenarios.cs)) : spawn, priorité des commandes, refus d’une fabrique sans solveur.
- Scénarios « physique : » ([`PhysiqueModeleScenarios`](../RacingGame.Harness/PhysiqueModeleScenarios.cs), références analytiques dans [`PhysiqueAnalytique`](../RacingGame.Harness/PhysiqueAnalytique.cs)) : cas H, S, V, K et T des contrats C1 à C4 de `docs/plans/etudes/migration-physique/` pour le mode opt-in `physicsModel` (plan 108). Les cas H, V, K, T1 à T10, T12 et les bancs passent. Filtre : `RG_ONLY="physique : "`.
- Scénarios « parc : » ([`ParcCouverture`](../RacingGame.Harness/ParcCouvertureScenarios.cs), références dans [`ParcAnalytique`](../RacingGame.Harness/ParcAnalytique.cs)) : matrice de couverture du plan 109 (trains indépendants et liés, compliance, surfaces, états du pneu, montes). Chaque cas passe sa référence analytique puis mesure le code de production ; les six cas « parc : trains » et les trois cas « parc : liés » mesurent le code de production ([`ParcTrains`](../RacingGame.Harness/ParcTrains.cs), [`ParcLies`](../RacingGame.Harness/ParcLies.cs)) ; références et tolérances intouchables. Le cas « parc : IndyCar embrayage » ([`ParcIndyCar`](ParcIndyCar.cs)) vérifie que l'embrayage de l'IndyCar recolle après un patinage à pleine charge ; `fingerprints/solver-m1.json` porte les empreintes du mode nouveau (`PhysicsModelRevision`). Filtre : `RG_ONLY="parc : "`.
- Scénarios « lien : » ([`LinkScenarios`](../../tests/RacingGame.EndToEnd.Tests/Lien/LinkScenarios.cs)) : protocole, dialogue, options à distance, pause liée, recommencer et quitter, rupture, autonome, session liée. Ils ouvrent un vrai tube dans le même processus, sans Godot ni fenêtre ; filtre : `RG_ONLY="lien :"`.
- Scénarios « natif : » ([`NativeHostScenarios`](../RacingGame.Harness/NativeHostScenarios.cs), suite complétée dans [`NativeHostScenarios.Api2.cs`](../RacingGame.Harness/NativeHostScenarios.Api2.cs)) : API C version 12 (cycle, erreurs, requête de session, dossier et verrou, lien, souris et affichage, repère de route `rg_host_road_frame`, état de route `rg_host_road_overlay`, textures et traces), constantes de `rg_host.h`, touches physiques (`rg_keys.h`, `rg_win_keys.h`). « natif : rejeu à pas fixe » ([`NativeHostScenarios.Replay.cs`](../RacingGame.Harness/NativeHostScenarios.Replay.cs)) : deux rejeux par l'API C avec `offline_step` = 1, images de 1/60 s, horloge virtuelle figée puis avancée de 50 ms entre deux images ; positions de la caisse exigées identiques au bit près. Filtre : `RG_ONLY="natif :"`.
- Scénarios « client de référence : » ([`ReferenceClientScenarios`](../../tests/RacingGame.EndToEnd.Tests/Client/ReferenceClientScenarios.cs)) : un client Python (`tools/reference_client/`, ctypes, en-têtes `rg_*.h` seuls) joue Sebring sec, sous la pluie avec trois adversaires, puis le rejeu de la partie, par l'API C seule. Liaison C (tailles et offsets des `static_assert`), couverture des vues (sans DLL, chaque feuille de vue, export et événement classé dans `besoins.json`), API seule et besoins couverts, un seul contrôle sur une seule partie (aucun fichier du jeu, symbole hors API, jeton de matériau ; exports appelés ou exemptés ; aucun besoin absent ni manque). La DLL NativeAOT est produite si périmée (MSVC requis) ; durée de la partie : environ 1 minute 30 en temps réel (10 s sec, 10 s pluie, 31 s d'enregistrement du rejeu, rejeu) ; à mesurer à la première exécution.

## Exécuter et diagnostiquer

Depuis la racine du dépôt, SDK .NET 10, sans Godot :

```powershell
dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles content/vehicles
```

Sans `--vehicles`, le dossier des packages est `vehicles` à côté du binaire s’il contient un package, sinon `content/vehicles` du dossier courant. Sans `--stages`, les circuits sont lus dans `stages` à côté du dossier des packages, sinon à côté du binaire. La suite exécute le contrat générique (`VehicleContractScenarios`) sur chaque package, puis les calibrations sur la Porsche 992 (`ReferenceVehicle` dans `Program.cs`), avec Imola 2024 pour les scénarios qui exigent un circuit. Les scénarios sans circuit utilisent une piste plate synthétique (`FlatTrack`). Pas par défaut : 400 Hz (2,5 ms), avec comparaisons à 800 Hz (1,25 ms). Code de sortie : `0` si tout passe, `1` si un contrôle échoue, `2` pour une erreur d’usage ou de chargement.

- **Contrat de véhicule** (`contrat des véhicules`), par package, à 400 Hz sur asphalte plat : manifeste validé ; 10 s au ralenti (vitesse < 0,1 m/s, hauteur stable à 5 mm entre 5 et 10 s) ; plein gaz en 1re pendant 5 s (> 5 m/s, régime ≤ zone rouge + 5 %) ; arrêt depuis 30 m/s en moins de 10 s ; volant à gauche à 15 m/s (lacet positif) ; couple FFB fini et inférieur à 500 N·m ; fichiers de banque présents.
- **`--check-vehicle <id>`** (`RacingGame.DevTools`) : validation du package puis fonctions présentes ou absentes. Les marqueurs de `model.tscn` (`DriverEye`, `SteeringWheel`, `WiperPivot`, `Keychain`, phares, feux, `Wheel*`) sont relevés par `\[node name="(\w+)"`. Code non nul si le package est invalide.
- **`--stage <id>`** : ne lance que les contrôles propres au circuit : franchissements chronométrés et rejeu avec un solveur de test ; pour `sebring`, aussi la carte de gomme, `SebringScenarios` (tour à 400 Hz ; les contrôles de chemins, vibreurs et stands d’Imola sont retirés, à réécrire sur Sebring), les trois contrôles d’IA, la fiche cible et les vibreurs de l’habitacle et du support capot. `tools/verify.ps1` lance un processus de ce type par circuit.
- **`--chassis metrics|queries|cpu`** (`RacingGame.DevTools`) : mesures de caisse (`ChassisContactScenariosTool.Measure`), sans suite. Incompatible avec `--stage`.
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

Sorties : par contrôle, `<VERDICT> [<s> s] <libellé>[: message]` avec `PASS`, `FAIL` ou `AVERT` (banc seulement) ; en fin, `DUREE`, `Résultats : <chemin>`, la liste des `FAIL` et le total. Code de retour : `0` si aucun `FAIL`, `1` sinon, `2` pour un argument ou un libellé inconnu. Le fichier de résultats (UTF-8 sans BOM) porte une ligne `verdict<TAB>empreinte<TAB>secondes<TAB>libellé` par contrôle, triée par libellé. L’empreinte couvre le verdict, le message et la sortie, hors lignes `~`.
- **Diagnostic d’un `FAIL`** : chercher le libellé dans `Program.cs` ou `Registres/`, lire le message et l’assertion. Vérifier véhicule, terrain, commandes et unités avant de toucher au solveur ou à un seuil.

### Lanceur, banc et preuve

Un processus par contrôle, `RG_JOBS` processus à la fois ; `tools/verify.ps1` lance cette suite en une seule commande, qui couvre tous les circuits. Un contrôle qui dépasse `RG_GUARD_SECONDS` (1 800 s) sort en `FAIL` et son arbre de processus est tué. Une exception, un processus planté ou sans verdict restent `FAIL`.

**Banc** (`--bench`, même commande) : un contrôle à la fois, `RG_JOBS` ignoré, rien d'autre sur la machine, GC concurrente du jeu (`DOTNET_gcConcurrent=1` ; avec `RG_JOBS=0` ou `--run-check`, le banc se relance dans un processus enfant : poser la variable avant lancement pour le déboguer directement). Il porte les mesures de temps réel ou de coût : coût de `Step` de l'eau et des plats à 4 000 Hz, cadences FFB, retards des axes, zéro allocation de la boucle, fréquences par défaut. Un seuil non tenu sort en `AVERT` (code 0) ; les autres exceptions restent `FAIL`. Liste des bancs : `RG_LIST=1` avec `--bench` (40 contrôles, dont trois bancs du peloton de 31 adversaires : tous du mode nouveau, grille mixte des quatre voitures, tous d'origine pour référence de coût ; `RealtimeBench.Peloton`, sec puis pluie et gomme, série puis 2 travailleurs, 1 000 pas/s à ±1 %, p99 du retard ≤ 1,0 ms, 0 lot abandonné, 0 octet ; la suite en compte 760). Durées mesurées : suite ~150 s, banc ~70 s. Les verdicts du banc dépendent de la machine ; un `AVERT` de cadence se confirme au repos.

Preuve de déterminisme et empreintes entre processus, ordres, cultures : section « Déterminisme et preuve » ci-dessus, `tools/headless-proof.ps1` et `tools/compare-headless.ps1`.

**Durée** : chaque ligne `PASS`/`FAIL` affiche entre crochets la durée du contrôle.

### Outils hors suite

Les outils (mesures, rapports, cartes, rejeux, calibrage, `--check-vehicle`, `--chassis`, `--write-session`) ne sont plus dans ce projet : ils s'exécutent avec [`RacingGame.DevTools`](../RacingGame.DevTools/README.md), dont le README liste chaque drapeau. Les types partagés avec la suite sont dans [`RacingGame.Harness`](../RacingGame.Harness/README.md).

`RG_ONLY`, `RG_LIST=1` et `RG_SKIP` restent ici. `--stage <id>` et `--bench` restent ici.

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

[`SolverFingerprintScenarios`](../RacingGame.Harness/SolverFingerprintScenarios.cs) protège les refactorisations du solveur. Pour chaque véhicule et chaque fréquence (400 et 1 000 Hz), dix manœuvres scriptées tournent sur asphalte plat. À chaque pas, un SHA-256 incrémental absorbe les bits de `VehicleFrame` et de `PhysicsTelemetry`, dans un ordre de champs écrit à la main. Un champ ajouté à ces types doit aussi entrer dans le hachage, puis la référence être régénérée.

- **Manœuvres** : départ et passages (16 s), rétrogradage et ABS (15 s), antipatinage (12 s), virage à la limite (22 s), aéro à haute vitesse (28 s), limiteur de stand à 80 km/h (12 s), consommation (40 s), barrière à 45 m (8 s), calage (9 s), `choc-frontal-degats` (60 km/h sur une barrière à 4 m, 4 s).
- **Octets alloués** : une seconde passe mesure les octets après 400 pas ; échec au-delà de la référence (0 aujourd’hui).
- **Commandes** : `RG_ONLY="Empreinte"`. `--update-fingerprints` réécrit `fingerprints/solver-m1.json` : réservé aux changements de comportement voulus, jamais à une refactorisation.
- **Révision** : `physicsModelRevision` (schéma 2) de `solver-m1.json` doit égaler `PhysicsModelRevision.Current` ; une empreinte qui change sans incrément échoue. `SolverRevision.Current` (11) n'est pas liée à cette empreinte.
- **Limite** : l’empreinte dépend du runtime .NET et du processeur ; comparer sur la même machine avec `git stash`.

## Composants physiques : caractérisation et pont bloqué

- **Caractérisation** : [`ComponentCharacterizationScenarios`](../RacingGame.Harness/ComponentCharacterizationScenarios.cs) compare `fingerprints/composants-m1.json` (7 variantes en mémoire de la 992 GT3 R, à 1 000 Hz) : branches de suspension, anti-roulis, cinématique, essieu rigide non couvertes par les quatre voitures. Référence enregistrée une seule fois avant l'extraction des composants (plan 121), jamais régénérée. Commande : `RG_ONLY="caractérisation des composants"`.
- **`--update-characterization`** : réécrit `composants-m1.json`. Réservé à la création de la référence ; une refactorisation qui la modifie est une régression. Faire tourner avec `RG_JOBS=1`.
- **Pont bloqué** (`SpoolDifferentialScenarios`, enregistré dans `Registres/RubberSurfaceChecks.cs`) : `pont bloque : formule`, `pont bloque : manifeste`, `pont bloque : virage a rayon constant`. Le virage à rayon constant vérifie que le pont impose Δω' = 0 (0,000 rad/s) contre 1,909 rad/s pour le différentiel ouvert à 1 000 Hz.
- **Commandes** : `RG_ONLY="pont bloque"`.

## Replay : enregistrer et rejouer des commandes

Contrôles du noyau [`RacingGame.Session.Replay`](../RacingGame.Session/Replay) ([format](../../docs/replay.md)), dans [`ReplayScenarios`](../RacingGame.Harness/ReplayScenarios.cs). Un replay ne contient que les commandes et l’état initial ; le rejeu re-simule dans une session neuve. `RG_ONLY="Replay"`.

- **Aller-retour** (`RoundTrip`) : 6 000 commandes aléatoires (NaN, -0, infinis compris) relues identiques champ par champ ; un garde-fou échoue si `DriverInputs` gagne un champ non codé.
- **Taille** (`SizeBound`) : moins de 4 Mo pour 160 000 pas ; ≈ 0,94 Mo pour des signaux lisses, ≈ 2,78 Mo au pire cas.
- **Transparence** (`RecorderIsTransparent`) : 3 000 publications identiques avec et sans enregistreur.
- **Tour re-simulé** (`DeterministicLap`) : tour d’ovale par l’IA à 85 %, égalité exacte sur ≈ 13 900 pas, sans tolérance ; ≈ 53 Ko.
- **Fichiers invalides** (`InvalidFiles`) : `InvalidDataException` à chaque troncature, signature fausse, versions 0, 4, 999 et 65535, versions 1 et 2 (le message demande de régénérer), octet altéré, comptes incohérents.
- **Compatibilité** (`Compatibility`) : `Exact` ; `Refus` pour un autre véhicule, circuit, fréquence ou révision du solveur ; `Avertissement` pour une empreinte de véhicule ou de circuit différente ou non vérifiable.
- **Enregistrement du joueur** (`RecordingScenarios`, « enregistrement : ») : l’hôte écrit sous `replays/` un essai de plus de 0,5 s (seuil abaissé pour le contrôle) et le recharge avec un verdict `Exact` ; réserve vide ; tour du joueur rejoué à l’identique ; zéro allocation par pas.

Options de `RacingGame.DevTools`, sans lancer la suite :

- `--ai-lap <véhicule> --stage <id> --record <fichier.rgreplay>` : l’IA à 85 % conduit un tour et le replay est écrit. Exemple : `--ai-lap 2024_porsche_992_gt3_r --stage sebring --record artifacts/replay/sebring.rgreplay` (≈ 300 Ko pour 157 s).
- `--ai-mode optimal` (avec `--ai-lap`) : enregistre le tour du chrono optimal ([`docs/replay.md`](../../docs/replay.md)), ≈ 515 Ko pour 265 s.
- `--replay-info <fichier>` : en-tête, véhicule, circuit, empreintes, paramètres, état initial, résultat.

## Cibles de calibrage et banc de limite

- Cibles : une bande par mesure dans `targets/<véhicule>.json` (`2024_porsche_992_gt3_r`, `mercedes_amg_gt3`, `porsche_992_gt3_cup`), schéma `targets/targets.schema.json` ; identifiant, groupe (`straight`, `dry`, `limit`, `aids`, `wet`, `qss`, `track`, `ffb`), bande, unité, confiance (`sourced`, `derived`, `validated`, `estimate`), source. Synthèse et références : `docs/calibration-references.md`. Aucune bande n'est codée dans les scénarios ; `tests/RacingGame.Physics.Tests/Calibrage/CalibrationTargetScenarios.cs` vérifie les fichiers (valides, uniques, sourcés) et exige chaque bande bloquante d'un groupe d'après les mesures du banc.
- `--calibration-report [--vehicle <id>] [--strict] [--out <fichier.tsv>]` (`RacingGame.DevTools`, `CalibrationReport` dans `RacingGame.Harness`) : toutes les bandes de `targets/` face à la mesure, une ligne par bande ; remplace le mode chantier.
- `--calibrate <véhicule>` (`RacingGame.DevTools`) : ligne droite et freinage (E1-E6, D3-D5, ABS et antipatinage) ; `--calibrate-real <véhicule> --group <groupe>` (`RacingGame.DevTools`) : mesures d'un groupe de cibles (`dry`, `wet`, `qss`) comparées à leur bande ; `--wetness-ref-mm <0,001 à 10>` (avec `--calibrate-real` seulement) remplace la référence de mouillage de l'eau du banc. `HandlingBenchScenarios` (tenue de route : sous-virage à rayon et vitesse constants, échelon de braquage) et `WetCalibrationBenchScenarios` (banc mouillé) portent le contrôle `banc réel : <véhicule>`.
- `--limit <véhicule>` (`RacingGame.DevTools`) : banc de limite (`LimitBenchMeasures`), mesures L1-L12 (pneu isolé par essieu à 100 km/h, voiture en R 80 m) et F1-F2 (retour de force), chacune avec sa bande ; CSV dans `artifacts/calibrage-reel/<véhicule>_limit.csv` (à résumer par script). `--limit-wet <composé>` ajoute L1, L2, L6 et L7 du composé sur `TarmacWet`, sans bande ni CSV.
- Bancs du groupe motopropulseur (`tests/RacingGame.Physics.Tests/Calibrage/PowertrainBench.cs`, plan 112) : essais G1 à G6 (moteur seul, frottements, inertie, turbo, rapports, transmission à couple imposé), H (énergie hybride), B1 à B3 (frein froid, μ(T), refroidissement du disque) et D1 (assistance de direction, sans modèle : aucune mesure). Un contrôle par véhicule, sans assertion de voiture complète, une ligne par essai face à sa cible ; seule une mesure non finie échoue. Lancement : `RG_ONLY="calibrage groupe motopropulseur"` (les quatre voitures) ou `RG_ONLY="calibrage groupe motopropulseur : indycar_2026_road"` ; sortie résumée sur la console.
- Contrôle `Run` « retour de force : ligne droite et arrêt sans vibration… » : bruit du couple à la base avec un angle de volant quantifié, limites 0,15 et 0,5 N·m efficaces et crête.
- `--lap <véhicule>` (`RacingGame.DevTools`, avec `--stage`, `LapDriverReport.Report`) : tour lancé du pilote (F3, colonne) ; plusieurs minutes, hors `Run`.
- **Variante du bloc `physicsModel` (A/B)** : `variants/<véhicule>.physicsmodel.json` (bloc `physicsModel`, copié au binaire). `RG_PHYSICS_MODEL=<fichier>` pose ce bloc sur la voiture de référence (Porsche 992 GT3 R) pour tout contrôle ou banc lancé dans le processus (`PhysicsModelVariant`) ; sans la variable, le bloc livré du manifeste. Les écarts de la variante se lisent par `--calibration-report`.

## Rapport de calibrage

Il n'y a plus de mode chantier ni de contrôle de réglage (marqueur et verdict `ECART` supprimés) : tout contrôle est un invariant (`Run`). Une mesure comparée à une bande se lit par `--calibration-report` de `RacingGame.DevTools` (voir `docs/vehicle-calibration.md`). Le contrôle transitoire « calibrage : bandes bloquantes (rapport strict, toutes les voitures) » exige qu'aucune bande non `estimate` ne soit hors cible ; il sera retiré au plan 3.

## Calibration sur circuit : variables utiles

`--stage <circuit> --lap <véhicule>` (`RacingGame.DevTools`) accepte `LAP_QSS_ONLY=1` (s’arrête après le temps quasi-statique et affiche l’enveloppe tous les 20 km/h) et `LAP_DEBUG=<fichier.csv>`. Pour recaler sur une télémétrie MoTeC, voir le [guide de calibration](../../docs/vehicle-calibration.md#recalage-sur-télémétrie-motec-2026-11-24-et-2026-11-25).
