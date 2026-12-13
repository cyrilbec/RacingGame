# Contrat — inventaire et mesures de référence

Écrit par le prompt 01, lu par les prompts 02, 03, 06, 09 et 10. Les prompts suivants n'ajoutent qu'une colonne « fait ».

## Mesures (prompt 01)

| Mesure | Valeur |
|---|---|
| Lignes de `src/RacingGame.Physics/VehicleSimulator*.cs` | 3 990 (28 fichiers) |
| Champs privés de `VehicleSimulator` | 100 (grep `private`/`internal` `_x ;` sur les fichiers partiels) |
| Branches `_modelState` (grep) | 27 lignes conditionnelles sur 33 occurrences, 10 fichiers |
| Contrôles de la suite headless (total, échecs) | non lancée, sur demande de l'utilisateur (étape 3 omise) |

Coût du pas (banc « coût du pas par voiture »), µs par pas, moyenne / 99e centile :

| Voiture | 1 000 Hz | 2 000 Hz |
|---|---|---|
| `2024_porsche_992_gt3_r` | 15,23 / 29,70 | 9,73 / 31,60 |
| `porsche_992_gt3_cup` | 18,18 / 35,80 | 8,16 / 12,60 |
| `mercedes_amg_gt3` | 13,92 / 28,40 | 10,23 / 19,90 |
| `indycar_2026_road` | 16,76 / 46,70 | 8,65 / 19,00 |

Échecs préexistants de la suite complète (libellés exacts) : non mesurés, suite complète non lancée sur demande de l'utilisateur.

## Contrôles qui passent par l'ancien mode ou par `ITireForceModel` (prompt 01)

Une ligne par contrôle qui échoue quand le solveur refuse un `VehicleSpecs` sans modèle, plus ceux qui citent `ITireForceModel`, `BrushTireForceModel` ou `SimulationSetup.TireForceModel`.

| Libellé du contrôle (fragment `RG_ONLY`) | Fichier et symbole | Cause | Sort prévu | Prompt | fait |
|---|---|---|---|---|---|
| frontière du modèle de pneu : adaptateur à brosses à l’identique… | `Program.cs`, `TireForceModelScenarios.Seam` (specs historiques) | ITireForceModel | à décider (échoue avec exception temporaire) | 03 | supprimé (injection seule ; faute NaN couverte par « défaut de simulation » via NanFrameSolver) |
| défaut de simulation : NaN injecté… | `SimulationFaultScenarios` (Porsche 992) | specs sans modèle | converti (échoue avec exception temporaire) | 02 | prompt 02 : specs du manifeste livré (mode physicsModel) ; NaN injecté dans la sortie du solveur (NanFrameSolver), ITireForceModel ignoré par ce mode |
| défaut de simulation : publié par l'hôte… | `SimulationFaultScenarios` (Porsche 992) | specs sans modèle | converti (échoue avec exception temporaire) | 02 | prompt 02 : specs du manifeste livré (mode physicsModel) ; NaN injecté dans la sortie du solveur (NanFrameSolver), ITireForceModel ignoré par ce mode |
| courbes du modèle de pneu à brosses… | `TireBrushScenarios.Curves` | ITireForceModel | à décider (passe avec exception temporaire) | 03 | prompt 03 : appelle BrushTireModel directement |
| angle de saturation selon la charge (Porsche 992) | `TireBrushScenarios.LoadDependentSaturation` | ITireForceModel | converti (échoue sans exception temporaire : ScaleForLoad alloue 98 352 octets ; échec préexistant, à signaler) | 03 | prompt 03 : BrushTireModel direct ; passe à HEAD, mais non enregistré dans Program.cs (retiré avec porscheLegacyPath, vérifié par RG_LIST au prompt 09) : le contrôle ne tourne plus |
| frontière : client factice (ProbeClient) | `FrontiereClientSessions` (`SimulationFactory` avec `TireForceModel = NanModel`) | ITireForceModel | converti (passe avec exception temporaire ; le script Fault n'a pas de contrôle propre) | 03 | prompt 03 : BrushTireModel direct, passe |
| banc de limite : porsche_992_gt3_cup, mercedes_amg_gt3, 2024_porsche_992_gt3_r, déterminisme | `HandlingBench.Limit` (`BrushTireForceModel.Instance`) | ITireForceModel | converti (passent avec exception temporaire) | 03 | prompt 03 : BrushTireModel direct, passe |
| physique : banc pneu historique (E1) | `PhysiqueModeleScenarios.Bancs` | ITireForceModel | converti (passe) | 03 | prompt 03 : BrushTireModel direct, passe |
| physique : banc pneu nouveau (E1, E7) | `PhysiqueModeleScenarios.Bancs` | ITireForceModel | converti (passe) | 03 | prompt 03 : BrushTireModel direct, passe |
| parc : AMG trains | `ParcAmg.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | compare au manifeste d'origine (variants/*.historique.json), retiré |
| parc : AMG assiette | `ParcAmg.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | compare au manifeste d'origine (variants/*.historique.json), retiré |
| parc : AMG pompage | `ParcAmg.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | compare au manifeste d'origine (variants/*.historique.json), retiré |
| parc : AMG montes | `ParcAmg.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | compare au manifeste d'origine (variants/*.historique.json), retiré |
| parc : AMG freinage en appui | `ParcAmg.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | compare au manifeste d'origine (variants/*.historique.json), retiré |
| parc : AMG transition sec/humide | `ParcAmg.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | compare au manifeste d'origine (variants/*.historique.json), retiré |
| parc : AMG direction | `ParcAmg.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | compare au manifeste d'origine (variants/*.historique.json), retiré |
| parc : AMG commandes enregistrées | `ParcAmg.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | compare au manifeste d'origine (variants/*.historique.json), retiré |
| parc : Cup trains | `ParcCup.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | compare au manifeste d'origine (variants/*.historique.json), retiré |
| parc : Cup assiette | `ParcCup.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | compare au manifeste d'origine (variants/*.historique.json), retiré |
| parc : Cup pompage | `ParcCup.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | compare au manifeste d'origine (variants/*.historique.json), retiré |
| parc : Cup montes | `ParcCup.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | compare au manifeste d'origine (variants/*.historique.json), retiré |
| parc : Cup freinage en appui | `ParcCup.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | compare au manifeste d'origine (variants/*.historique.json), retiré |
| parc : Cup transition sec/humide | `ParcCup.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | compare au manifeste d'origine (variants/*.historique.json), retiré |
| parc : Cup direction | `ParcCup.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | compare au manifeste d'origine (variants/*.historique.json), retiré |
| parc : Cup commandes enregistrées | `ParcCup.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | compare au manifeste d'origine (variants/*.historique.json), retiré |
| parc : GT3 R trains | `ParcGt3R.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | compare au manifeste d'origine (variants/*.historique.json), retiré |
| parc : GT3 R assiette | `ParcGt3R.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | compare au manifeste d'origine (variants/*.historique.json), retiré |
| parc : GT3 R pompage | `ParcGt3R.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | compare au manifeste d'origine (variants/*.historique.json), retiré |
| parc : GT3 R montes | `ParcGt3R.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | compare au manifeste d'origine (variants/*.historique.json), retiré |
| parc : GT3 R freinage en appui | `ParcGt3R.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | compare au manifeste d'origine (variants/*.historique.json), retiré |
| parc : GT3 R transition sec/humide | `ParcGt3R.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | compare au manifeste d'origine (variants/*.historique.json), retiré |
| parc : GT3 R direction | `ParcGt3R.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | compare au manifeste d'origine (variants/*.historique.json), retiré |
| parc : GT3 R commandes enregistrées | `ParcGt3R.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | compare au manifeste d'origine (variants/*.historique.json), retiré |
| parc : IndyCar trains | `ParcIndyCar.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | charge ou compare au manifeste d'origine (historique), retiré |
| parc : IndyCar assiette | `ParcIndyCar.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | charge ou compare au manifeste d'origine (historique), retiré |
| parc : IndyCar pompage | `ParcIndyCar.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | charge ou compare au manifeste d'origine (historique), retiré |
| parc : IndyCar cibles | `ParcIndyCar.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | charge ou compare au manifeste d'origine (historique), retiré |
| parc : IndyCar montes | `ParcIndyCar.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | charge ou compare au manifeste d'origine (historique), retiré |
| parc : grille mixte montes | `ParcGrilleMixte.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | livré contre origine (HistoricalManifest), retiré |
| parc : grille mixte quatre voitures : série = parallèle, historiques = grille historique | `ParcGrilleMixte.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | grille historique, retiré |
| parc : grille mixte retour arrière | `ParcGrilleMixte.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | solver.json et manifestes d'origine, retiré |
| parc : grille mixte Reset et LoadState | `ParcGrilleMixte.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | état d'une voiture d'origine, retiré |
| parc : grille mixte rejeu | `ParcGrilleMixte.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | empreinte de la copie d'origine, retiré |
| parc : grille mixte circuit mouillé | `ParcGrilleMixte.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | modes alternés dont l'origine, retiré |
| physique : H1 historique au bit | `PhysiqueModeleScenarios*.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | solver.json, retiré |
| physique : H3 signatures croisées (m6\|opp=550 contre legacy et inverse) | `PhysiqueModeleScenarios*.cs` | specs sans modèle / manifeste historique | supprimé (09) | 09 | opposait la signature du mode nouveau à `PhysicsModelSignature.Legacy` sur une voiture sans bloc, retirée avec le mode historique ; absent de la liste du prompt 01, constaté par RG_LIST au prompt 09 |
| physique : H4 refus de chargement | `PhysiqueModeleScenarios*.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | base : manifeste d'origine, retiré |
| physique : H4b producteur linkage | `PhysiqueModeleScenarios*.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | base : manifeste d'origine, retiré |
| physique : H5 grille de 8 mixte | `PhysiqueModeleScenarios*.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | specs d'origine, retiré |
| physique : H7 retour arrière | `PhysiqueModeleScenarios*.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | solver.json, retiré |
| physique : H8 Reset et LoadState | `PhysiqueModeleScenarios*.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | voiture d'origine, retiré |
| physique : S1 planification | `PhysiqueModeleScenarios*.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | base : manifeste d'origine, retiré |
| physique : S2 série = parallèle | `PhysiqueModeleScenarios*.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | base : manifeste d'origine, retiré |
| physique : S3 Reset puis rejeu | `PhysiqueModeleScenarios*.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | base : manifeste d'origine, retiré |
| physique : S4 fréquences effectives | `PhysiqueModeleScenarios*.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | base : manifeste d'origine, retiré |
| physique : T11 solveur du mode nouveau | `PhysiqueModeleScenarios*.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | specs d'origine, retiré |
| physique : P6 variante GT3 R | `PhysiqueModeleScenarios*.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | base : manifeste d'origine, retiré |
| physique : banc train historique | `PhysiqueModeleScenarios*.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | manifeste d'origine, sans bloc, retiré |
| physique : banc train nouveau | `PhysiqueModeleScenarios*.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | chargeur du manifeste d'origine, retiré |
| moteur : frottements, M3 bloc absent = empreintes historiques | `PowertrainPhysicsScenarios.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | Verify de solver.json, retiré |
| hybride : H6 bloc absent = empreintes historiques | `PowertrainPhysicsScenarios.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | Verify de solver.json, retiré |
| freins : thermique, B3 bloc absent = empreintes historiques | `PowertrainPhysicsScenarios.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | Verify de solver.json, retiré |
| Empreinte du solveur au bit près : <voiture> (4) | `Program.cs, SolverFingerprintScenarios.Verify` | specs sans modèle / manifeste historique | supprimé (06) | 06 | référence solver.json, retirée |
| révision du solveur : écriture refusée sans incrément | `Program.cs, VerifyRevisionWrites` | specs sans modèle / manifeste historique | supprimé (06) | 06 | copie de solver.json, retirée |
| traces de glisse (Porsche 992) | `Program.cs (porscheLegacyPath)` | specs sans modèle / manifeste historique | supprimé (06) | 06 | chargeait HistoricalManifest de la Porsche, retiré |
| adhérence mouillée | `Program.cs (porscheLegacyPath)` | specs sans modèle / manifeste historique | supprimé (06) | 06 | chargeait HistoricalManifest de la Porsche, retiré |
| vent : physique | `Program.cs (porscheLegacyPath)` | specs sans modèle / manifeste historique | supprimé (06) | 06 | chargeait HistoricalManifest de la Porsche, retiré |
| carcasse du pneu | `Program.cs (porscheLegacyPath)` | specs sans modèle / manifeste historique | supprimé (06) | 06 | chargeait HistoricalManifest de la Porsche, retiré |
| tour optimal : ancien mode identique | `Program.cs (porscheLegacyPath)` | specs sans modèle / manifeste historique | supprimé (06) | 06 | chargeait HistoricalManifest de la Porsche, retiré |
| adversaires : voitures indépendantes | `Program.cs (porscheLegacyPath)` | specs sans modèle / manifeste historique | supprimé (06) | 06 | chargeait HistoricalManifest de la Porsche, retiré |
| banc : peloton de 31 adversaires, tous du mode d'origine | `Program.cs, RealtimeBench.Peloton` | specs sans modèle / manifeste historique | supprimé (06) | 06 | PackMode.AllHistorical retiré |
| banc : peloton, grille mixte des quatre voitures | `Program.cs` | specs sans modèle / manifeste historique | supprimé (06) | 06 | modes alternés dont l'origine : retiré (PackMode retiré, le peloton « livrés » reste) |
| surfaces : freinage... (Porsche 992 à roue coulissante) | `Program.cs (LegacyPorsche / VehicleKinematicsScenarios.Legacy)` | specs sans modèle / manifeste historique | supprimé (06) | 06 | specs sans bloc physicsModel, refusées au chargement (hors liste utilisateur : échouent par construction) |
| carrossage du pneu (roue coulissante) | `Program.cs (LegacyPorsche / VehicleKinematicsScenarios.Legacy)` | specs sans modèle / manifeste historique | supprimé (06) | 06 | specs sans bloc physicsModel, refusées au chargement (hors liste utilisateur : échouent par construction) |
| cinématique intégrée : égalité sans bloc | `Program.cs (LegacyPorsche / VehicleKinematicsScenarios.Legacy)` | specs sans modèle / manifeste historique | supprimé (06) | 06 | specs sans bloc physicsModel, refusées au chargement (hors liste utilisateur : échouent par construction) |
| cinématique intégrée : centre de roulis | `Program.cs (LegacyPorsche / VehicleKinematicsScenarios.Legacy)` | specs sans modèle / manifeste historique | supprimé (06) | 06 | specs sans bloc physicsModel, refusées au chargement (hors liste utilisateur : échouent par construction) |
| cinématique intégrée : conservation de l'énergie | `Program.cs (LegacyPorsche / VehicleKinematicsScenarios.Legacy)` | specs sans modèle / manifeste historique | supprimé (06) | 06 | specs sans bloc physicsModel, refusées au chargement (hors liste utilisateur : échouent par construction) |
| cinématique intégrée : direction par la crémaillère | `Program.cs (LegacyPorsche / VehicleKinematicsScenarios.Legacy)` | specs sans modèle / manifeste historique | supprimé (06) | 06 | specs sans bloc physicsModel, refusées au chargement (hors liste utilisateur : échouent par construction) |
| hub de suspension | `Program.cs (LegacyPorsche / VehicleKinematicsScenarios.Legacy)` | specs sans modèle / manifeste historique | supprimé (06) | 06 | specs sans bloc physicsModel, refusées au chargement (hors liste utilisateur : échouent par construction) |
| cinématique des véhicules : Porsche 992 | `Program.cs (LegacyPorsche / VehicleKinematicsScenarios.Legacy)` | specs sans modèle / manifeste historique | supprimé (06) | 06 | specs sans bloc physicsModel, refusées au chargement (hors liste utilisateur : échouent par construction) |
| cinématique des véhicules : Mercedes-AMG GT3 | `Program.cs (LegacyPorsche / VehicleKinematicsScenarios.Legacy)` | specs sans modèle / manifeste historique | supprimé (06) | 06 | specs sans bloc physicsModel, refusées au chargement (hors liste utilisateur : échouent par construction) |
| parc : liés pont rigide | `Program.cs (LegacyPorsche / VehicleKinematicsScenarios.Legacy)` | specs sans modèle / manifeste historique | supprimé (06) | 06 | specs sans bloc physicsModel, refusées au chargement (hors liste utilisateur : échouent par construction) |

Causes : `specs sans modèle`, `HistoricalManifest`, `ITireForceModel`. Sorts : `converti` (même intention, voiture livrée ou variante avec modèle), `réécrit` (intention conservée, autre mesure), `supprimé` (raison : il ne teste que le mode ou l'interface retirés). Prompt : 02 pour `converti` et `réécrit`, 03 pour `ITireForceModel`, 06 pour les empreintes et bancs de l'ancien mode.
