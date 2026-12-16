# Prompt 02 — Projet Reference.Tests et tests du comparateur

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-reference.md](contrat-reference.md), [contrat-projets.md](contrat-projets.md).

- **Objectif** : créer le projet `tests/RacingGame.Reference.Tests`, les types du contrat sous `src/RacingGame.Harness/References/` en squelettes (corps `throw new NotImplementedException()`, `ReferenceCatalog.All` vide), et **écrire les tests d'abord** : ils échouent tant que le prompt 03 n'a pas fourni le code.
- Fichiers de départ : `tests/RacingGame.Physics.Tests/RacingGame.Physics.Tests.csproj`, `Socle.cs`, `xunit.runner.json`, `GlobalUsings.cs` (modèle), `tests/ProjectGraph.props` (une entrée RgProject : copier celle de Physics.Tests), `tests/Directory.Build.props`, `tests/unit.slnf` (modèle de tests/reference.slnf), `RacingGame.sln`, `tests/RacingGame.Tests.Support` (classes TestVehicles et TestPaths), `src/RacingGame.Harness/RacingGame.Harness.csproj`. Le sous-agent ne cherche rien d'autre.
- **Projet** : `Category="tests"`, `Aot="false"`, références `Harness`, `Session`, `Physics`, `Tests.Support` (mêmes paquets que `Physics.Tests`), `Socle.cs` à un test `Le_projet_teste_son_assemblage`, solution `tests/reference.slnf`, entrée dans `RacingGame.sln`. `Data/` copié en sortie.
- **Tests** (cas numériques du contrat) : `ComparateurTests` (aucun écart, tolérance, NaN, longueur, canal absent, canal inattendu, `@hz`, temps `1,5 s`, texte de `Format`), `FichierTests` (aller-retour au bit, culture `fr-FR` et `tr-TR` : mêmes octets, `Sha256` stable), `JournalTests` (dossier temporaire par `Path.GetTempPath` + `Guid` : fichier sans ligne de journal, ligne d'empreinte différente, ligne conforme ; la logique est une méthode `JournalCheck.Verify(string dataDirectory)` du squelette), `CourseConformeTests` (`Course_conforme_a_sa_reference(string id)` en `Theory` ; sans course, une ligne `"(catalogue vide)"` qui appelle `Assert.Skip`).
- **Contrôles** : build Release de `tests/reference.slnf` sans erreur ; `./tools/test.ps1 -Palier unit,architecture -Only Socle` n'est pas concerné ; lancer une fois `dotnet test tests/reference.slnf -c Release --filter "FullyQualifiedName~Comparateur"` : les tests échouent par `NotImplementedException` et par aucune autre cause.
- **Ne pas** : implémenter le comparateur, le format ni le journal.
- **Critère de sortie** : commit `test(plan 127): projet Reference.Tests et tests du comparateur`. Acquis : nombre de tests écrits, noms des types squelettes, chemin de `tests/reference.slnf`.
