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
| angle de saturation selon la charge (Porsche 992) | `TireBrushScenarios.LoadDependentSaturation` | ITireForceModel | converti (échoue sans exception temporaire : ScaleForLoad alloue 98 352 octets ; échec préexistant, à signaler) | 03 | prompt 03 : BrushTireModel direct, passe |
| frontière : client factice (ProbeClient) | `FrontiereClientSessions` (`SimulationFactory` avec `TireForceModel = NanModel`) | ITireForceModel | converti (passe avec exception temporaire ; le script Fault n'a pas de contrôle propre) | 03 | prompt 03 : BrushTireModel direct, passe |
| banc de limite : porsche_992_gt3_cup, mercedes_amg_gt3, 2024_porsche_992_gt3_r, déterminisme | `HandlingBench.Limit` (`BrushTireForceModel.Instance`) | ITireForceModel | converti (passent avec exception temporaire) | 03 | prompt 03 : BrushTireModel direct, passe |
| physique : banc pneu historique (E1) | `PhysiqueModeleScenarios.Bancs` | ITireForceModel | converti (passe) | 03 | prompt 03 : BrushTireModel direct, passe |
| physique : banc pneu nouveau (E1, E7) | `PhysiqueModeleScenarios.Bancs` | ITireForceModel | converti (passe) | 03 | prompt 03 : BrushTireModel direct, passe |
 |
Causes : `specs sans modèle`, `HistoricalManifest`, `ITireForceModel`. Sorts : `converti` (même intention, voiture livrée ou variante avec modèle), `réécrit` (intention conservée, autre mesure), `supprimé` (raison : il ne teste que le mode ou l'interface retirés). Prompt : 02 pour `converti` et `réécrit`, 03 pour `ITireForceModel`, 06 pour les empreintes et bancs de l'ancien mode.
