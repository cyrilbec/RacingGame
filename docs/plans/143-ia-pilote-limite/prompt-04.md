# Prompt 04 — Outil de génération relançable, tests longs déplacés

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-generation.md](contrat-generation.md), [contrat-fichiers.md](contrat-fichiers.md).

- Objectif et périmètre : `AiLimitGenerator` et `AiLimitTool` selon le contrat ; `LimitRefiner` sait reprendre à une génération donnée ; deux couples importés et livrés pour les tests : Cup à Sebring et IndyCar à Long Beach (réglage `-course`). Aucune autre génération : elle est au prompt 08.
- Fichiers de départ : `src/RacingGame.Harness/AiLineGenerator.cs` (`AiLineGenerator.Generate`), `src/RacingGame.DevTools/AiLinesTool.cs`, `src/RacingGame.DevTools/LimitLabTool.cs`, `src/RacingGame.DevTools/Program.cs`, `src/RacingGame.AI/Limit/LimitRefiner.cs` (`LimitRefiner.Run`), `src/RacingGame.AI/Limit/LimitLineOptimizer.cs`, `src/RacingGame.AI/Limit/LimitLapWatch.cs`, `src/RacingGame.AI/LapSimulation.cs` (`LapSimulation.RunStint`, `LapRunOptions`), `src/RacingGame.Race.Server/AiLineSource.cs`.
- Reprise du raffineur : son état (moyenne, meilleur point et son score, réglage meilleur, numéro de génération) se lit et se restaure. Les tirages dépendent déjà de la graine et du numéro de génération.
- `WetValidated` reste faux tant que le prompt 07 n'a pas branché l'eau ; l'étape de pluie de l'outil appelle le scénario que ce prompt-là fournira.
- Partie historique du fichier : celle du fichier de contenu actuel si elle est utilisable, sinon le repli de `AiLineSource`, rendu accessible sans le recopier.
- Déplacer vers `tests/RacingGame.Reference.Tests/Ia/LimitLongTests.cs`, sans changer un seuil : `Laps_the_oval` et `Refiner_is_deterministic_and_never_slower`. Vérifier par les durées affichées qu'il ne reste pas de test de plus d'une seconde dans `tests/RacingGame.AI.Tests/Limite` ; déplacer aussi ceux qui dépassent. `LimitFixtures` passe dans `src/RacingGame.Harness/`.
- Tests nouveaux, dans le même fichier (ovale, 2 générations, population 4) :
  - interrompu après une génération puis repris : fichier identique, octet pour octet, à celui d'une traite ;
  - état d'une autre révision : ignoré, le couple repart de zéro ;
  - couple utilisable : sauté ; couple en échec : `LimitVerdict` écrit, et le suivant est traité.
- Mesures à rapporter : durée réelle de l'import des deux couples, durée d'une génération à Sebring, durée des tests avant et après le déplacement.
- Scénarios d'itération : `./tools/test.ps1 -Palier reference -Only LimitLong` ; `-Palier unit -Only Limit` ; `-Palier unit -Only LignesApprises` ; `-Palier reference -Only IaRythme` ; `-Palier architecture`.
- Critère de sortie : tests passés ; les deux couples livrés ont 10 tours valides en conditions du jeu. Si l'un ne se valide pas à pneus froids avant le prompt 05, le livrer par l'étape 4 du contrat (affinage fin), et le dire.
