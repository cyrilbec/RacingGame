# Prompt 05 — Style branché dans `AiDriver` : niveau, régularité, erreurs

Modèle : Sonnet, thinking high (égalité au bit sans style et zéro allocation dans le pas)

Contrats à lire : [contrat-pilotes.md](contrat-pilotes.md) (§ 3 et 4), [contrat-scenarios.md](contrat-scenarios.md).

- **Objectif.**
  - Brancher `AiDriver.Style` (§ 4) : zones de freinage, facteur par tour, erreurs, `IsWet`, `LapFactor` et `WetGripField.MeanGrip`.
  - Fixer `AiLevel.LapTimeSensitivity` à la valeur S du prompt 01 (« Acquis » de l'index).
- **Fichiers de départ.**
  - `src/RacingGame.AI/AiDriver.cs`, `DriverStyle.cs` et `AiLevel.cs` (prompt 04).
  - `src/RacingGame.AI/WetGripField.cs` et `SpeedProfile.cs` (`SpeedProfile.Fill`).
- **Règles.**
  - Ne modifier ni `contrat-scenarios.md`, ni `IaRythmeScenarios`, ni `IaRythmeTests`, ni `StyleTests`, ni leurs seuils. Un seuil faux donne `Bloqué (échec : …)`, avec les chiffres.
  - Sans style, aucun calcul ne change : `-Only AiOptimalReplay`, `-Only AiDriver`, `-Only CourseTroisTours` et `-Only Determinisme` passent sans régénération.
  - Aucune allocation dans `GetCommand` : S6.
- **Scénarios d'itération.**
  - `./tools/test.ps1 -Palier reference -Only IaRythme` ;
  - `-Palier unit -Only Style` ;
  - les quatre fragments de non-régression ci-dessus ;
  - `-Palier unit,architecture`.
- **Critère de sortie.**
  - S1 à S6 et U1 à U4 passent.
  - Le compte rendu donne :
    - les meilleurs tours de S1, rapportés à T_ref ;
    - l'étalement de S2 ;
    - les écarts de S3 ;
    - le nombre de tours hors limites de S4.
