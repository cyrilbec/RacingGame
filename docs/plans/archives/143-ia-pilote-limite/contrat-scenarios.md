# Contrat — scénarios

Lu par les prompts 05, 06, 07 et 09. **Les seuils sont intouchables** : un seuil inatteignable donne `Bloqué (échec : …)` avec les chiffres mesurés.

## Conditions communes

- Couples : Cup à Sebring et, si la ligne le dit, IndyCar à Long Beach, avec le bloc `limit` du contenu. Bloc non `Usable` : échec avec la commande `--ai-limit` à lancer.
- `T_ref` = plus petit `ValidationLapSeconds` du bloc. Conditions du jeu : `OpponentModel`, `TireStart` nul.
- Harnais : `src/RacingGame.Harness/IaLimiteScenarios.cs`. Tests : `tests/RacingGame.Reference.Tests/Ia/IaLimiteTests.cs`.
- Pose de départ : `LapRunOptions.Spawn` (`VehicleSpawn?`, nul : pose actuelle).
- « Rejoint » : écart à la ligne sous 1,5 m et cap sous 0,5 rad pendant 2 s ; distance et durée comptées jusqu'au début de ces 2 s.

## Hors de la ligne (prompt 05)

| Id | Nom | Déroulé | Seuil |
|---|---|---|---|
| H1 | `DepartGrille` | Les deux couples, 4 premières poses de `GridSpawns.Behind`, une voiture à la fois, 1 tour. | Aucune perte, aucun mur ; ligne rejointe en 200 m au plus. |
| H2 | `DepartDecale` | Les deux couples, arrêt à 8 stations réparties, décalage de ±4 m borné au couloir, 1 tour. | Ligne rejointe en 200 m au plus ; tour bouclé. |
| H3 | `ContreSens` | Les deux couples, arrêt à 4 stations, cap à 90° puis 180° de la ligne. | Ligne rejointe en 40 s au plus. |
| H4 | `NezAuMur` | IndyCar à Long Beach, 4 stations bordées d'un mur, nez à 1 m du mur, cap à 60°. | Ligne rejointe en 40 s au plus. |
| H5 | `SansBoucle` | Résultats de H3 et H4. | `RecoveryCount` ≤ 3 par essai. |
| H6 | `Consignes` | Cup, tour lancé : décalage de +1,5 m puis −1,5 m tenu 10 s (rampe de 2,5 m/s), puis plafond à 30 m/s pendant 10 s. | Écart au chemin décalé ≤ 1,5 m ; vitesse ≤ 31 m/s passé le temps de freiner à 10 m/s². |

- 200 m : la correction s'éteint sur `8 + 0,3 v` mètres, soit 23 m à 50 m/s ; 7 m d'écart tombent sous 1,5 m en 2 longueurs. Le reste couvre l'accélération depuis l'arrêt.
- 40 s : trois reculs de 4, 8 puis 12 s au plus, 2 s d'arrêt avant chacun, et 10 s de marge pour repartir.

## Rythme et intégration (prompt 06)

Pilotes fabriqués par `AiRoster`, donc par le chemin du jeu.

| Id | Nom | Déroulé | Seuil |
|---|---|---|---|
| L1 | `NiveauCent` | Cup, emplacements 0 à 7, niveau 100, 1 + 3 tours. | Aucune perte ; meilleur tour ≤ 1,010 × `T_ref`, comme S1 du plan 141. |
| L2 | `OrdreDesNiveaux` | Les deux couples, `Neutral`, niveaux 50, 80 et 100, 1 + 2 tours. | T50 > T80 > T100 ; écart à T100 égal à `AiLevel.GapOf` à ±0,005. |
| L3 | `DixTours` | Les deux couples, emplacement 3, `MistakeRate` 0,03, niveau 100, 1 + 10 tours. | Ni perte, ni mur, ni sortie. |
| L4 | `MemeGraine` | Cup, emplacement 2, deux fois 1 + 2 tours. | Temps identiques au bit. |
| L5 | `ZeroAllocation` | Cup, 30 s de `GetCommand` après 1 tour, à cheval sur un changement de tour. Collection `Allocations`. | 0 octet. |
| L6 | `HistoriqueIdentique` | Ligne de version 1, puis spéciale ouverte synthétique : pilote de `AiRoster` contre pilote construit comme au plan 141, 60 s. | Commandes identiques au bit. |
| L7 | `CransDeRepli` | Palier `unit`, `AiLineSourceTests`, ovale. | Bloc valide → cran 1 ; empreinte altérée → cran 2 et un avertissement ; `LimitVerdict` posé, spéciale ouverte ou fichier illisible → pilote historique ; aucune exception. |
| L7b | `RevisionPerimee` | Palier `unit`, `AiLineSourceTests`, ovale : `Probe`, `Optimizer`, puis `Pilot` différente dans un bloc du contenu, puis dans un bloc du cache. | `StaleRevision`, cran 2, un avertissement qui nomme la révision et la commande ; cache réécrit avec les révisions courantes. |

L'équivalent de L7b pour l'enveloppe est écrit au prompt 02 (`LimitEnvelopeSourceTests`).

## Pluie et banc (prompt 07)

| Id | Nom | Déroulé | Seuil |
|---|---|---|---|
| L8 | `Pluie` | Les deux couples, 50 mm/h, eau liée, niveau 100, 1 + 3 tours. | Ni perte, ni mur, ni sortie ; meilleur tour > 1,02 × le sec. Sinon `WetValidated` faux et pilote historique, vérifié par le même scénario. |
| L9 | `PluieSansAllocation` | Cup sous la pluie, 30 s couvrant 5 relectures de l'eau. Collection `Allocations`. | 0 octet. |
| B1 | `AdversairesScenarios_CircuitLoad`, disposition « limite » | 31 IA de `AiRoster`, 1 000 et 2 000 Hz. | 0 octet ; aucun `AVERT` dans `RealtimeBench`. |
