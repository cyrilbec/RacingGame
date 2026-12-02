# Prompt 01 — Mode chantier

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-tests.md](contrat-tests.md).

- Objectif et périmètre : donner au harnais headless la classe « réglage » : `RunTuned`, marqueur de chantier, ligne `ECARTS`, liste des écarts, refus de la validation complète tant que le marqueur existe. Aucun contrôle n'est encore reclassé (prompt 02) : ce prompt ne change le résultat d'aucun contrôle existant.
- Fichiers de départ :
  - `src/RacingGame.Physics.Headless/Program.cs` : `Run` (l.733), compteurs `executed`, `failures`, `runIndex`, drapeau `--update-fingerprints` (l.61-63), filtre `RG_ONLY` (l.79-80), fin de programme (code de retour).
  - `src/RacingGame.Physics.Headless/CheckFilter.cs`, `CheckFilterScenarios.cs` : modèle pour le contrôle invariant du mode chantier.
  - `tools/verify.ps1` (l.80-83, l.127-135, lots) et `tools/verify-quick.ps1` (l.29).
  - `src/RacingGame.Physics.Headless/README.md` (l.187-190) : résolution du dossier `fingerprints/`.
- À faire :
  1. `RunTuned`, marqueur, ligne `ECARTS : n`, selon le contrat. Créer et commiter le marqueur (une ligne : `plan 31-calibrage-reel`).
  2. Contrôle invariant `mode chantier : RunTuned rapporte sans échouer, Run échoue` : il exerce la logique sur des actions factices (une qui réussit, une qui lève), avec et sans marqueur, sans dépendre du marqueur réel. Extraire pour cela la décision dans une petite classe statique testable (`TunedCheck`), que `RunTuned` appelle.
  3. `verify-quick.ps1` : ligne `ECARTS : n` et `artifacts/verification/ecarts.txt`. `verify.ps1` : échec immédiat sans `-HeadlessOnly` si le marqueur existe.
  4. Compléter la section « Commandes de régénération » du contrat : pour chaque référence régénérable du projet Headless (`fingerprints/solver.json`, carte de gomme d'Imola de `RubberBaselineTool`, hashes ou empreintes JSON de véhicule cités par les contrôles), le fichier et la commande exacte, vérifiée en la lançant une fois sans changement (diff vide attendu).
  5. `src/RacingGame.Physics.Headless/README.md` : six lignes sur le mode chantier. `docs/regles-agents.md`, section « Scénarios et seuils » : une ligne renvoyant à ce README.
- Ne pas modifier les contrôles existants ni leurs seuils.
- Scénarios d'itération : `RG_ONLY="mode chantier|filtre RG_ONLY"` ; fin de prompt : headless complet (`AGENTS.md`).
- Critère de sortie : headless complet sans `FAIL`, ligne `ECARTS : 0` affichée ; `./tools/verify.ps1` sans `-HeadlessOnly` refuse de démarrer (le vérifier, puis ne pas aller plus loin) ; régénérations à diff vide.
- Acquis proposés : nom de la classe de décision, chemin du marqueur, nombre de références régénérables.
