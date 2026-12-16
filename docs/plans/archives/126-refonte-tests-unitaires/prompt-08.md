# Prompt 08 — Unitaires de Physics, lot B

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-portage.md](contrat-portage.md), [contrat-classement.md](contrat-classement.md).

- **Objectif** : après le lot A (Acquis du prompt 07), porter dans `tests/RacingGame.Physics.Tests` les sites `unitaire` de cible `Physics` et de lot `B` de `inventaire.tsv`.
- Fichiers de départ : `inventaire.tsv` du plan (lignes du lot B), les `Registres/*Checks.cs` qu'elles citent, les classes `*Scenarios` appelées, `src/RacingGame.Physics.Headless/Registres/SuiteContext.cs` (`SuiteContext.LoadSpecs`), `tests/RacingGame.Tests.Support` (`TestVehicles`, `TestPaths`). Le sous-agent ne cherche rien d'autre.
- **Portage** : contrat de portage. Un registre dont tous les sites sont portés disparaît. Ordre conseillé : un registre à la fois, build du projet de tests entre deux ; commits intermédiaires permis.
- **Cas à surveiller** : classes utilisées aussi par un site `reste` (elles vont dans `RacingGame.Harness`) ; sites qui lisent `testdata/` ou `fingerprints/` ; mesures d'allocation (`Allocations`) ; méthodes qui lisent des champs privés par réflexion (`InternalsVisibleTo` de Physics vers `RacingGame.Physics.Tests` : le remplacer par l'accès direct n'est pas demandé, la réflexion reste).
- **Ne pas modifier** : assertions, seuils, valeurs attendues, empreintes ; un seuil faux ou un échec préexistant = `Skip` avec raison, selon le contrat.
- **Contrôles** : ceux du contrat de portage (projet `Physics.Tests`).
- **Critère de sortie** : commit `test(plan 126): unitaires de Physics, lot B`. Acquis : nombre de sites et de libellés portés, tests `Skip`, registres supprimés.
