# Prompt 05 — Tests d'architecture : projets, contrat d'hôte, état statique

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-portage.md](contrat-portage.md), [contrat-classement.md](contrat-classement.md).

- **Objectif** : porter dans `tests/RacingGame.Architecture.Tests` les sites `architecture` des registres `FrontiereClientChecks` et `SlopeSkyChecks` (ceux dont la cible est `test:`), retirer ceux de cible `compilation:` avec la raison citée dans l'inventaire, et ajouter deux tests nouveaux.
- Fichiers de départ : `src/RacingGame.Physics.Headless/Registres/FrontiereClientChecks.cs`, `src/RacingGame.Physics.Headless/Registres/SlopeSkyChecks.cs`, `ArchitectureScenarios.cs` (`ArchitectureScenarios.Verify`, `VerifyComponents`), `ContratHoteScenarios.cs` et `ContratHoteScenarios.Composition.cs`, `FrontiereScenarios.cs`, `FrontiereSurfaceScenarios.cs`, `ClientRegistry.cs`, `ClientReaders.cs` ; `inventaire.tsv` du plan ; `tests/ProjectGraph.props`.
- **Portage** : contrat de portage, avec ces précisions. Les racines `SourceRoot()` et `RepositoryRoot()` à base de `[CallerFilePath]` deviennent `TestPaths.Source` et `TestPaths.Repository`. Les références de projet que les règles réfléchissent (Contract, Loader, Native, Composition, `RacingGame.Client.Probe`) s'ajoutent à `Architecture.Tests` dans `tests/ProjectGraph.props`. Les sites qui exécutent une session (ticks, octets alloués, adversaires, vue rejouée) sont `reste` : ne pas les porter.
- **Deux tests nouveaux** (classe `Socle...Tests` du projet) :
  1. `tests/ProjectGraph.props` : les entrées `RgProject` sont exactement les `.csproj` de `tests/`, et les références déclarées égalent les `ProjectReference` du `csproj` (même forme que `ArchitectureScenarios.VerifyProjects`).
  2. État statique : réflexion sur les assemblages Physics, Session, AI, ForceFeedback, Controls, Audio, Frontend et Host ; aucun champ statique non `readonly` ni `const` (champs générés par le compilateur exclus), aucune propriété statique à mutateur, sauf lignes de `tests/RacingGame.Architecture.Tests/etat-statique.txt` (`Type.Champ;raison`, une raison propre à chaque ligne). Écrire le test, lancer, lister les écarts, les justifier un à un ; en indiquer le nombre dans le compte rendu.
- **Ne pas modifier** : le texte des règles ni leurs listes fermées (partiels de `GameHost`, `CompositionTerms`) ; un écart se signale.
- **Contrôles** : ceux du contrat de portage (projet `Architecture.Tests`, palier `architecture`).
- **Critère de sortie** : commit `test(plan 126): règles d'architecture du contrat d'hôte et état statique`. Acquis : nombre de sites portés, retirés, laissés (`reste`) ; nombre de lignes de `etat-statique.txt`.
