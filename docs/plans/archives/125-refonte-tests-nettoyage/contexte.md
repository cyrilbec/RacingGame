# Chantier « refonte des tests : nettoyage, outils, gel » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

Cadrage, symptôme, critères de réussite et pré-mortem : [cadrage-refonte-tests.md](../etudes/cadrage-refonte-tests.md) (option D, décidée le 2026-12-15). Ce plan est le premier des trois que prévoit la fiche ; les plans 2 (unitaire et architecture) et 3 (références et fin) s'écriront chacun au moment de leur lancement.

## Faits établis (2026-12-15)

- La suite compte 770 contrôles bloquants et 40 bancs (`RG_LIST=1`, avec et sans `--bench`), dont 32 appels `RunTuned`.
- Les corps `RunTuned` mêlent des invariants (aides présentes, passages croissants, valeurs finies) et des bandes de réglage. C'est le cas de `CalibrationScenarios.VerifyDriverAids`, `CalibrationScenarios.VerifyPerformance` et `DamageScenarios.PorscheSpecs`. Seul `CalibrationTargetScenarios.Verify` ne contient que des bandes. `CalibrationTargetScenarios.Invariants` n'est enregistré nulle part.
- Modes outils : huit sont des outils purs. Les autres partagent leur classe avec des contrôles : `RubberBaselineTool`, `DrainageMapTool`, `ReplayScenarios`, `MltpExport`, `VehicleContractScenarios`, `CalibrationScenarios`, `HandlingBenchScenarios`, `LimitBenchScenarios`, `SoilScenarios`, `OffTrackGripScenarios`, `DamageScenarios`, `ChassisContactScenarios`. `LapDriver` dépend de `CalibrationScenarios`.
- `FlatTrack`, `LoadSpecs` et `LoadConfiguration` sont définis dans `Program.cs` et partagés avec les contrôles.
- Physics n'expose pas ses internals à Headless : trois scénarios lisent des champs privés de `VehicleSimulator` par réflexion. Frontend, Host et Host.Native les exposent.
- `tools/godot/verify_vehicle.gd` est préchargé par sept outils de `tools/godot` (bake, capture, hitch_lap, mesures). Ce n'est pas un test.
- Python : 34 fichiers `test_*.py`, dont 3 en pytest et les autres en unittest. pytest 9.2 est installé et en collecte 243 sans erreur ; une partie échoue (pas de décompte complet). Seul `test_import_ac_track.py` est lancé par `verify.ps1`.

## Décisions

- 2026-12-15 : **pas de passe complète de mesure** (refus de l'utilisateur). Les retraits se choisissent à la lecture du code, aucun sur un critère de durée.
- 2026-12-15 : **`src/RacingGame.DevTools` et `src/RacingGame.Harness`** dans `src/` plutôt que `tools/` : les règles de build et `ProjectGraph.props` ne s'appliquent qu'à `src/`. Harness porte ce que partagent les outils et les contrôles ; il servira aux projets de tests des plans 2 et 3.
- 2026-12-15 : **calibrage**. Les bandes sortent des contrôles vers un rapport texte de DevTools, et les invariants restent des `Run`. Pour ne pas perdre la détection des régressions de réglage d'ici le plan 3, un contrôle bloquant transitoire, « calibrage : bandes bloquantes », appelle le rapport en mode strict.
- 2026-12-15 : **validation de la liste de retraits**. Le prompt 01 produit la liste et le prompt 02 ne s'exécute que si l'utilisateur l'a validée (ligne `Validé : oui`). L'orchestrateur s'arrête donc entre les deux prompts.
- 2026-12-15 : **référence anti-régression du plan**, faute de suite complète : la liste des libellés `RG_LIST=1` est comparée à chaque prompt, et seuls les écarts prévus par le prompt sont admis.
- 2026-12-15 : **scripts Godot**. Les `verify_*.gd` vont dans `tests/godot/`, sauf `verify_vehicle.gd`, qui reste dans `tools/godot/`.
- 2026-12-15 : **gel en dernier**, pour que les prompts du plan puissent encore retirer et renommer. Après le gel, un ajout à l'ancienne suite passe par une ligne de `gel.txt`, visible dans le diff.
