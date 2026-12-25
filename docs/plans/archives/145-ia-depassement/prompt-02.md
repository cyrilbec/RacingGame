# Prompt 02 — Les attaques aboutissent

Modèle : Sonnet, thinking high (comportement de course, aucun contact ajouté)

Contrats à lire : [contrat-scenario.md](contrat-scenario.md), [contrat-course.md](../../144-ia-course/contrat-course.md).

- **Objectif.** Faire passer D1 en corrigeant la cause établie au prompt 01 (`docs/mesures/ia-depassement.md`, Acquis).
- **Fichiers de départ.** `src/RacingGame.AI/RacecraftPlanner.cs`, `src/RacingGame.AI/RacecraftPlanner.Modes.cs`, `src/RacingGame.AI/RacecraftPlanner.Traffic.cs`, `src/RacingGame.AI/RacecraftSettings.cs`, `tests/RacingGame.AI.Tests` (tests de `RacecraftPlanner`).
- **Règles.** Scénarios et seuils intouchables (D1, C1 à C5, R1 à R8). Zéro allocation dans `Decide`. Un changement de règle se reporte dans `contrat-course.md`, avec un test unitaire qui échoue avant.
- **Scénarios d'itération.** `-Palier reference -Only VoitureLente`, `-Only Depassement`, `-Only PremierVirage` ; `-Palier unit -Only Racecraft` ; `-Palier unit,architecture`.
- **Fin de prompt.** R1 à R8 et C2, C4, une fois, en arrière-plan.
- **Critère de sortie.** D1, C2, C4 et R1 à R8 passent. Sinon `Bloqué (échec : …)` avec les mesures de D1 avant et après.
