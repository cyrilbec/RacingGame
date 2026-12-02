# Prompt 03 — Cibles en données

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-cibles.md](contrat-cibles.md).

- Objectif et périmètre : sortir les bandes de calibrage du C# vers `targets/<id>.json`, à valeurs identiques. Aucune bande ne change de bornes ; seule la confiance apparaît. Aucun manifeste n'est modifié.
- Fichiers de départ :
  - `src/RacingGame.Physics.Headless/CalibrationTargets.cs` : `Band` (l.6), `Informative` (l.12), `ClassOf` (l.14), `For` (l.21), `B` (l.44), `Dry` (l.47), `Wet` (l.61).
  - `src/RacingGame.Physics.Headless/CalibrationTargetScenarios.cs` (l.22), `HandlingBenchScenarios.cs` (l.83, affichage `OK` / `HORS` / `HORS(est)`), `WetCalibrationBenchScenarios.cs`.
  - `src/RacingGame.Physics.Headless/CalibrationScenarios.cs` : `PerformanceBands` (l.562), `VerifyPerformance` (l.567) ; `Program.cs` l.246-250 et l.413-420.
  - `src/RacingGame.Physics.Headless/RacingGame.Physics.Headless.csproj` : copie de `fingerprints/` vers la sortie, à imiter pour `targets/`.
- À faire :
  1. Écrire un petit programme jetable (ou un contrôle temporaire) qui sérialise `CalibrationTargets.For(id)` des trois voitures au format du contrat ; en tirer les trois fichiers ; le supprimer.
  2. Schéma `targets.schema.json` ; chargeur dans `CalibrationTargets` (lecture une fois, hors de tout pas de simulation) ; suppression des bandes en dur.
  3. `PerformanceBands` de la Mercedes : cibles E1, E2, E4 de `mercedes_amg_gt3.json`, confiance `estimate` ; `VerifyPerformance` lit les cibles du groupe `straight` pour toute voiture qui en déclare ; l'appel en dur de `Program.cs` disparaît.
  4. Boucle de `Program.cs` sur les groupes présents dans le fichier, en `RunTuned`.
  5. Contrôles invariants (`Run`) : chaque fichier de `targets/` est valide contre le schéma, chaque voiture livrée a son fichier, `min ≤ max`, `id` uniques, toute cible `sourced` ou `derived` a une `source` non vide et sans « est. ».
- Ne pas modifier les bornes : une bande qui diffère de `HEAD` à la migration = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY="calibrage réel|banc réel|cibles"` ; fin de prompt : headless complet (`AGENTS.md`).
- Critère de sortie : 0 `FAIL`, `ECARTS : 0` ; pour chaque voiture et chaque groupe, la sortie des contrôles `calibrage réel` donne les mêmes mesures et les mêmes bornes qu'avant le prompt (comparer deux journaux filtrés, avant et après).
- Acquis proposés : chemins des trois fichiers, nombre de cibles par confiance.
