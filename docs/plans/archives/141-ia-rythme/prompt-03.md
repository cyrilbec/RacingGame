# Prompt 03 — Génération des 20 lignes apprises

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-ligne.md](contrat-ligne.md) (§ 2 et 4).

- **Objectif.**
  - Générer les fichiers `content/stages/<circuit>/ai/<véhicule>.line.json` des 4 véhicules sur les 5 circuits.
  - Les commiter avec un rapport et un test de fraîcheur.
- **Étapes.**
  1. `dotnet build src/RacingGame.DevTools -c Release`, puis `dotnet run --project src/RacingGame.DevTools -c Release --no-build -- --ai-lines`.
     - Le lancer en arrière-plan : la génération peut prendre plus d'une heure. Attendre sa fin, sans relance ni interruption.
     - Ne rien lancer d'autre de lourd pendant ce temps.
  2. Copier la sortie de l'outil dans `docs/mesures/ia-lignes.md`, sous forme de tableau : une ligne par couple, puis les couples sans fichier et leur raison.
  3. Test `tests/RacingGame.AI.Tests/Ia/LignesApprisesTests.cs` :
     - chaque fichier `content/stages/*/ai/*.line.json` se charge, a `SchemaVersion` 1 et `Learned` vrai, et `NodeCount` correspond au couloir rebâti par `LineOn` ;
     - `ValidationLapSeconds` contient 5 éléments ;
     - une empreinte périmée écrit un avertissement (`AVERT`) dans la sortie du test sans le faire échouer.
- **Fichiers de départ.**
  - `src/RacingGame.DevTools/AiLinesTool.cs` et `src/RacingGame.AI/LearnedLine.cs` (prompt 02).
  - `tests/RacingGame.AI.Tests/Ia/TourOptimalScenarios.cs`, pour retrouver comment les tests localisent `content/`.
- **Règles.**
  - Ne pas modifier l'outil ni la physique pour faire passer un couple. Un couple sans fichier est consigné avec sa raison.
  - Si Sebring en `porsche_992_gt3_cup` n'a pas de fichier, le prompt est `Bloqué (échec : …)` : les prompts 04 et 05 en dépendent.
- **Scénarios d'itération.**
  - `./tools/test.ps1 -Palier unit -Only LignesApprises` ;
  - `-Palier unit,architecture`.
- **Critère de sortie.**
  - Fichiers, rapport et test commités.
  - Le compte rendu donne :
    - le nombre de couples avec fichier sur 20 ;
    - le tour et la marge (`Pace / SearchPace`) de Sebring en Porsche Cup ;
    - la durée totale de la génération.
