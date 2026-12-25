# RacingGame.DevTools

Exécutable des outils qui ne sont pas des contrôles : mesures, rapports, cartes, rejeux et calibrage. Il ne lance aucune suite ; chaque drapeau s'exécute seul et rend `0` (`2` pour un usage invalide). Il lit la bibliothèque [`RacingGame.Harness`](../RacingGame.Harness/README.md) et le solveur ; les contrôles vivent dans les projets de [`tests/`](../../tests/README.md).

Lancement, depuis la racine du dépôt :

```powershell
dotnet run --project src/RacingGame.DevTools -c Release -- --check-vehicle porsche_992_gt3_cup
```

Drapeaux (`Usage` dans [`DevToolsOptions.cs`](DevToolsOptions.cs)) :

- `--vehicles <dossier>`, `--stages <dossier>` : dossiers des packages et des circuits (mêmes défauts que Headless).
- `--stage <id>` : circuit des outils qui en ont besoin.
- `--road-frames <id> <sortie.json>` : repères de la route et vérifications de projection (`RoadFramesTool`).
- `--bank-report <id>` : relevé du dévers et de la différence seconde des hauteurs (`BankReportTool`).
- `--ffb-benchmark cpu|realtime [--stage id]` : banc du retour de force (`FfbPhysicsBenchmark`, `FfbRealtimeCadenceBenchmark`).
- `--ffb-replay …` : rejeu FFB (`FfbReplay`).
- `--ai-diagnose --vehicle <id> --stage <id>` : diagnostic de l'IA sur un circuit.
- `--ai-lines [--content dossier] [--stage id] [--vehicle id] [--iterations N] [--parallel N] [--pairs N] [--force] [--work dossier]` : cherche puis valide les lignes apprises des couples circuit et véhicule (`AiLinesTool` ; cœur `Harness.AiLineGenerator`). Au moins 17 itérations par couple. Calcule `--pairs` couples de front (autant que de processeurs par défaut) ; saute les lignes à jour et les échecs déjà constatés (`artifacts/ia-lignes/echecs/`), sauf avec `--force`, nécessaire après un changement du code de l'IA.
- `--ai-rhythm-report` : rapport du rythme des IA (`AiRhythmReportTool`). `--ai-rhythm-diagnostic` : diagnostic du rythme et du repli (`AiRhythmDiagnosticTool`). `--ai-race-report` : course entre IA, scénarios C1 à C5 et R1 à R8 ou course choisie ; sans argument, aide (`AiRaceReportTool`).
- `--lap <véhicule> --stage <id>` : rapport de tour (`LapDriverReport`).
- `--build-rubber-map --stage <id> [--car-laps 600] [--spread 0.35] [--seed 1]` : écrit `rubber.bin` et la section `rubber` du `stage.json` (`RubberBaselineTool`).
- `--build-drainage-map --stage <id>` : écrit `water.bin` et la section `water` (`DrainageMapTool`).
- `--chassis metrics|cpu|queries` : mesures de caisse (`ChassisContactScenariosTool`).
- `--check-vehicle <id>` : validation du package puis fonctions présentes ou absentes (`VehicleContractScenariosTool`).
- `--ai-lap <véhicule> --stage <id> --record fichier.rgreplay [--ai-mode regular|optimal]` : enregistrement d'un tour de l'IA (`ReplayScenariosTool`).
- `--determinism-report <fichier>` : rapport `clé=valeur` d'empreintes de la simulation, à comparer entre machines ([`docs/determinisme.md`](../../docs/determinisme.md), `DeterminismReportTool`).
- `--replay-info fichier.rgreplay` : lecture des informations d'un replay.
- `--retour <dossier> [--avant s]` : rejeu d'un signalement fait en jeu, télémétrie CSV et résumé (`Harness/RetourReplay`, [retours](../../tools/retours/README.md)).
- `--export-mltp --vehicle <id> --stage <id> [--out dossier]` : export MLTP (`MltpExportTool`).
- `--calibrate <véhicule>` (`CAL_BALANCE=1`, `CAL_TRAIL=1`) : rapports d'équilibre et de freinage dégressif (`CalibrationScenariosTool`).
- `--calibrate-real <véhicule> [--group dry|wet|qss] [--wetness-ref-mm x]` : calibrage sur journaux réels (`CalibrationScenariosTool`).
- `--limit-lab [--vehicle id] [--stage id] [--compound gomme] [--fuel kg] [--lat --brk --trl --drv part] [--kerb m] [--inset m] [--laps n] [--refine sortie [--gen n]] [--tuning fichier] [--check n] [--zones] [--tires] [--trace csv --tracelap n] [--sweep fichier]` : tours et affinage du pilote à la limite, avec contacts, sorties de piste et accélération maximale (`LimitLabTool`).
- `--limit-probe [--vehicle id] [--bias %]` : enveloppe g-g-v de ce pilote (`LimitProbeTool`).
- `--limit <véhicule> [--limit-wet composé]` : banc de limite (`LimitBenchScenariosTool`, `HandlingBenchScenariosTool`).
- `--offtrack-calibration` : tableau hors piste (`SoilScenariosTool`, `OffTrackGripScenariosTool`).
- `--damage-report [--stage id]` : rapport des dégâts (`DamageScenariosTool`).
- `--calibration-report [--vehicle id] [--strict] [--out fichier.tsv]` : rapport de calibrage (`CalibrationReportTool`).
- `--feel-report [--vehicle id] [--only préfixe[,préfixe]] [--serial] [--json fichier.json] [--compare précédent.json] [--strict]` : ressenti des voitures face à des bandes cibles (`FeelReportTool`, [`docs/vehicle-calibration.md`](../../docs/vehicle-calibration.md#rapport-de-ressenti---feel-report)).
- `--physics-view [--vehicle id] [--only manœuvre[,manœuvre] | --lap circuit[,circuit]] [--out dossier]` : enregistre les manœuvres, ou un tour de l'IA par circuit, de la visualisation 3D dans `artifacts/physics-view/<véhicule>/` (`PhysicsViewTool`, [`tools/physics_view`](../../tools/physics_view/README.md)) ; lancé par `view.py`.
- `--ai-recompute [--status] [--couples circuit/véhicule,…] [--force] [--threads N] [--work dossier]` : met à jour les IA du jeu en enchaînant `--ai-lines`, `--ai-envelopes` et `--ai-limit` (`AiRecomputeTool`) ; saute ce qui est à jour, reprend où il s'est arrêté, écrit son avancement dans `artifacts/ia-limite/campagne.json` (`AiCampaign`) et s'arrête quand un fichier `arret` y apparaît. `--status` relève seulement ce qui est à refaire. Codes : 2 arguments, 3 un autre calcul travaille dans ce dossier.
- `--ai-limit --observe [--generations N] --stage id --vehicle id` : apprentissage de zéro du pilote à la limite, relevé dans `artifacts/ia-apprentissage/` et jamais livré ; `--ai-limit --courses <dossier> --work <dossier>` : tracés des états calculés avant les relevés. Fenêtre : `tools/ai_learning/`.
- `--fit-public <véhicule> [--threads n (4 au plus par défaut)] [--seed n] [--max-iter n (0 : sensibilités seules)] [--input fit.json] [--out proposition.json]` : calage des paramètres inconnus sur les cibles publiques (les non identifiables sont figés, une cible de contrôle reste hors calage), rapport d'identifiabilité et de sensibilité, proposition seulement ; `--fit-public <véhicule> --apply proposition.json` l'applique à `vehicle.json` (`PublicFitTool`, [`docs/vehicle-calibration.md`](../../docs/vehicle-calibration.md#calage-sur-données-publiques---fit-public)).
- `--write-session <véhicule|-> <spéciale|-> [--replay fichier] [--content racine] [--set option=valeur]` : écrit la requête de session du dossier utilisateur Godot (`SessionWriter`) ; la dernière ligne de sortie est le chemin écrit.
- `--reference-record <id|all> --justification "<texte>" [--data dossier]` : réécrit les courses de référence (`tests/RacingGame.Reference.Tests/Data/<id>.rgref`) et ajoute une ligne à `journal.tsv` (date, id, SHA-256, justification) ; code 2 sans justification de 15 caractères au moins. Enveloppe : `tools/references.ps1 -Record <id|all> -Justification <texte>`.

Règle de placement : un outil dont la sortie ne sert qu'à lire un résultat va ici ; un type partagé avec la suite va dans `RacingGame.Harness`.
