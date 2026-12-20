# Contrat — mesures et références figées

Lu par les prompts 01, 04, 05 et 10. Les valeurs mesurées par le prompt 01 sont inscrites dans les tests comme constantes et rapportées dans « Acquis ». Aucun prompt suivant ne les modifie.

## Mesure 1 — contacts asymétriques (porte)

- **Scénario** : `ContactAsymetriqueScenarios` (`src/RacingGame.Harness/`). C'est une boucle autonome de deux `VehicleSimulator` (Porsche `porsche_992_gt3_cup`, voies plates de `SyntheticStage`), sans `PhysicsSession`, pilotée par commandes scriptées. On compare deux résolutions :
  - **symétrique** : `CarContactSolver.Resolve` sur les deux corps, appliqué au pas suivant, comme aujourd'hui ;
  - **asymétrique** :
    - la voiture B est vue par A comme un `RemoteCarBody`, alimenté par l'état de B au pas s − L_pas et prédit jusqu'au pas s (`contrat-contacts.md`) ;
    - A résout la paire et reçoit l'impulsion ;
    - B reçoit `ApplyExternalImpulse` au pas s + L_pas, avec L_pas = L × `SimulationRate.SubStepsPerBatch` et L = 1.
- **Cas** :
  - **choc arrière** : en ligne droite, A à 110 km/h percute B à 80 km/h. Les deux voitures gardent l'accélérateur fixe et ne freinent pas.
  - **choc latéral en courbe** : sur un rayon de 120 m à 90 km/h côte à côte, A braque de 0,05 rad vers B pendant 0,3 s.
  - Chaque cas tourne à 1 000 et à 2 000 Hz.
- **Indicateurs**, sur la fenêtre [premier contact − 0,1 s, + 0,5 s] :
  - ΔV de chaque voiture : norme de (v(fin) − v(début)) ;
  - impulsion totale reçue par A, en N·s (somme des normes des impulsions par pas) ;
  - interpénétration maximale (recouvrement maximal des sphères), en m.
- **Seuil de porte** : en asymétrique, le ΔV de A, le ΔV de B et l'impulsion totale restent à ±10 % du symétrique, dans les 4 combinaisons (2 cas × 2 fréquences). L'interpénétration reste inférieure ou égale à celle du symétrique + 0,01 m.
- **Tests** : `tests/RacingGame.Reference.Tests/Multijoueur/ContactAsymetriqueTests.cs`. Les valeurs symétriques (ΔV A, ΔV B, impulsion, par cas et par fréquence) y sont figées en constantes `SymRearDvA1000`, etc., à ±0,5 %. Elles servent de référence au prompt 05.

## Mesure 2 — reproductibilité et parité du peloton

- **Scénario** : `PelotonScenarios` (`Harness`).
  - Composition par `SessionComposer`, comme `GameHost.AiOpponentFactory` : `AiDriver`, `RacingLine.Constant` sur `DrivableCorridor`, `OpponentPace` = 0,8, capacité de `CalibrationScenarios.MeasureEnvelope`, ou la valeur en cache utilisée par l'hôte.
  - Le joueur est piloté par un `AiDriver` de même réglage.
  - Il y a 8 adversaires, avec des départs répartis sur le tour (station i × longueur / 9, ligne de course). Aucun contact n'est attendu : `PhysicsSession.CarContactCount` = 0 est vérifié.
- **Cas** : l'ovale `SyntheticStage.Oval()`, sur 3 tours, et Sebring (`sebring`, `SebringFixture`), sur 2 tours. Porsche Cup, 1 000 Hz, gomme et eau par défaut.
- **Mesures** :
  - deux exécutions identiques au bit près (poses de toutes les voitures à chaque pas, par empreinte SHA-256) : le résultat est consigné, quel qu'il soit ;
  - le temps au tour de chaque IA, par voiture et par tour.
- **Tests** : `tests/RacingGame.Reference.Tests/Multijoueur/PelotonPariteTests.cs`.
  - Les temps au tour sont figés en constantes, avec une tolérance de ±0,5 %. Ce critère s'applique ensuite à tous les prompts.
  - Le test de reproductibilité au bit est écrit seulement si la mesure le confirme. Sinon, la cause est consignée dans « Acquis » et le test est marqué `Skip` avec cette raison.

## Mesure 3 — coût du pas avec 31 IA (référence de banc)

- **Lancement** : `./tools/test.ps1 -Palier bench -Only CircuitLoad` (`RealtimeAdversaireTests.AdversairesScenarios_CircuitLoad`), sur une machine au repos. La session doit être locale : vérifier `SESSIONNAME`, puisque le Bureau à distance plafonne la cadence.
- **À relever** : les lignes `~` (coût moyen du pas et quantile 99 %) et les `AVERT`, à 2 000 Hz, réparti et en peloton. Ajouter une ligne équivalente à 1 000 Hz si le test ne la donne pas, comme variante de la `Theory`.
- **Critère du prompt 10** : le coût moyen du pas reste inférieur ou égal à la référence × 1,10. Aucun `AVERT` n'apparaît dans `RealtimeAdversaireTests` ni dans `RealtimeBench`.

## Références de non-régression (tous les prompts)

- Sans adversaire, la sortie est identique au bit près :
  - `AdversairesScenarios_SoloIdentical` ;
  - l'empreinte du solveur (`DeterminismeTests`) ;
  - `ParallelismeScenarios_BitIdentical` et `ParallelismeScenarios_BitIdenticalOffRoad`.
- Aucune allocation dans le pas : `AllocationsHoteTests` (`RacingGame.Host.Tests`) et les tests d'allocation de `AdversairesScenarios`.
