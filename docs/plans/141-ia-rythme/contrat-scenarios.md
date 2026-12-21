# Contrat — scénarios du rythme

Lu par les prompts 04, 05, 06 et 07. Le prompt 04 écrit les scénarios (S1 à S6 et U1 à U4), le prompt 06 écrit S9 et S10, et le prompt 07 écrit S8. **Les seuils sont intouchables** : un seuil inatteignable donne `Bloqué (échec : …)`, avec les chiffres mesurés.

## Conditions communes

- **Course et ligne.**
  - Sebring, `porsche_992_gt3_cup`, sur le sec, sauf mention contraire.
  - Ligne : `content/stages/sebring/ai/porsche_992_gt3_cup.line.json`, chargée par `LearnedLineFile.Load`.
  - Le scénario échoue avec le message « régénérer : --ai-lines » si `Check` ne rend pas `Usable`.
  - Le tour du fichier vaut T_ref = min(`ValidationLapSeconds`).
- **Relais.** `LapSimulation.RunStint(…, options: new LapRunOptions { OpponentModel = true })`, une IA seule sur la piste, avec `DriverStyle(DriverPersonality.Draw(1, slot), niveau, 1, slot)`.
- **Emplacement.**
  - Harnais : `src/RacingGame.Harness/IaRythmeScenarios.cs`.
  - Tests : `tests/RacingGame.Reference.Tests/Ia/IaRythmeTests.cs` pour S1 à S8, et `tests/RacingGame.AI.Tests/Ia/StyleTests.cs` pour U1 à U4.

## Scénarios de course (palier `reference`)

| Id | Nom du test | Déroulé | Seuil |
|---|---|---|---|
| S1 | `NiveauCent` | Emplacements 0 à 7, niveau 100, 1 tour d'échauffement et 3 tours lancés chacun. | Aucun relais perdu ; meilleur tour de chacun ≤ 1,010 × T_ref. |
| S2 | `Etalement` | Résultats de S1. | (max − min des meilleurs tours) / min ≥ 0,003. |
| S3 | `OrdreDesNiveaux` | Emplacement 0 en `DriverPersonality.Neutral`, niveaux 50, 80 et 100, 1 tour d'échauffement et 2 tours lancés chacun. | T50 > T80 > T100 (meilleurs tours) ; T(L)/T100 − 1 à ±0,005 de `AiLevel.GapOf(L)` pour L = 50 et 80. |
| S4 | `DixTours` | Emplacement 3, avec la personnalité de `Draw(1, 3)` mais `MistakeRate` = 0,03, niveau 100, 1 tour d'échauffement et 10 tours lancés. | Aucun relais perdu. Le nombre de tours hors limites est seulement relevé dans la sortie. |
| S5 | `MemeGraine` | Emplacement 2, niveau 100, 1 tour d'échauffement et 2 tours lancés, deux fois de suite. | Temps identiques au bit près ; `Draw(2, 2)` ≠ `Draw(1, 2)`. |
| S6 | `ZeroAllocation` | Emplacement 1, niveau 100. On mesure `GC.GetAllocatedBytesForCurrentThread` autour de 30 s simulées de `GetCommand`, après 1 tour d'échauffement. | 0 octet. |
| S8 | `Pluie` | Emplacement 0 en `Neutral`, niveau 100, pluie installée comme dans le scénario de pluie existant que le prompt 07 retrouve par grep (`TrackWaterState` dans `src/RacingGame.Harness`), pilote avec `BindsWetGrip` et eau liée. 1 tour d'échauffement et 3 tours lancés. | Aucun relais perdu ; meilleur tour > 1,02 × le meilleur tour sec de S3 au niveau 100. |

## Scénarios de branchement

| Id | Projet | Déroulé | Seuil |
|---|---|---|---|
| S9 | `tests/RacingGame.Host.Tests`, nom `LesIaRoulent` | Session libre à Sebring, voiture du joueur à l'arrêt, 3 adversaires `porsche_992_gt3_cup`, `OpponentCapability` nul, cache dans un dossier temporaire. On avance de 20 s simulées. | Chaque adversaire a parcouru au moins 150 m. Origine `Content` pour la ligne. |
| S10 | `tests/RacingGame.Race.Tests`, nom `AiLineSourceTests` | `SyntheticStage.Oval()` et `porsche_992_gt3_cup`, contenu absent, cache temporaire. | 1er `Resolve` : `Computed`, et le fichier de cache existe. 2e source, même cache : `Cache`. Fichier de cache dont l'empreinte est modifiée : `Computed` de nouveau, avec un avertissement. Fichier de contenu valide écrit dans un dossier temporaire : `Content`. |

## Tests unitaires (palier `unit`, `tests/RacingGame.AI.Tests/Ia/StyleTests.cs`)

| Id | Contenu |
|---|---|
| U1 | Les valeurs de référence d'`AiRandom` du contrat des pilotes, § 1. |
| U2 | Les valeurs de référence de `DriverPersonality.Draw` (§ 2) ; bornes de 1 000 tirages dans les plages du § 2. |
| U3 | Les valeurs de référence d'`AiLevel` (§ 3, S = 1 passé explicitement) ; `GapOf(50)` = 0,05, `GapOf(80)` = 0,02, `GapOf(100)` = 0, `GapOf(−5)` = 0,10. |
| U4 | Pour `DriverStyle`, deux suites de 20 `NextLapFactor(false)` après `Reset()` sont identiques. Avec `Neutral` au niveau 100, le facteur vaut 1. Au niveau 0, avec `Neutral` et S = 1, il vaut 0,9. |
