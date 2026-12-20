# Prompt 04 — Pénalités, drapeaux et course de trois tours

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-directeur.md](contrat-directeur.md) (sections « Pénalités », « Drapeaux », « Tests »).

- **Objectif** : départ anticipé, limites de piste et drapeaux du joueur dans le directeur ; scénario headless d'une course complète de trois tours, qui devient la référence du chantier.
- **Fichiers de départ** :
  - `src/RacingGame.Race.Server/RaceDirector.cs` et ses fichiers du prompt 03 ;
  - `src/RacingGame.Session/OpponentState.cs` (`OffRoadShare01`), `CarAppearance` dans `Messages.cs` ;
  - `src/RacingGame.Harness/AdversairesScenarios.cs` (`CircuitLoad`, modèle de composition à IA) et `ParcGrilleMixte` côté banc ;
  - `tests/RacingGame.Reference.Tests/Multijoueur/` (emplacement du test de référence).
- **Tests** :
  - `tests/RacingGame.Race.Tests/RacePenaltyTests.cs`, `RaceFlagTests.cs` (cas du contrat) ;
  - `src/RacingGame.Harness/CourseTroisToursScenarios.cs` et `tests/RacingGame.Reference.Tests/Multijoueur/CourseTroisToursTests.cs` (critères du contrat).
- **Règles** :
  - Après ce prompt, `CourseTroisToursScenarios` et ses seuils sont intouchables ; un seuil faux plus tard = `Bloqué (échec : …)`.
  - Aucune allocation entre S et la fin de course.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier unit -Only Race` ;
  - `-Palier reference -Only CourseTroisTours` et `-Only CourseConforme` ;
  - `-Palier bench -Only RealtimeAdversaire`, une fois en fin de prompt : ajouter à `AdversairesScenarios.CircuitLoad` un cas « course » (`RaceLaps` = 3, 31 IA, 1 000 et 2 000 Hz) à côté des cas existants, inchangés ; aucun `AVERT`, 0 octet ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : les tests passent ; durée de la course de trois tours, ordre final et pénalités dans le compte rendu.
