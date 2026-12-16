# Prompt 07 — Projet bout en bout

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-projets.md](contrat-projets.md), [contrat-portage.md](contrat-portage.md), [contrat-inventaire.md](contrat-inventaire.md).

- **Objectif** : créer `tests/RacingGame.EndToEnd.Tests`, y porter les sites `porte:EndToEnd` et `sonde` de `inventaire-restes.tsv`, ajouter les deux pilotes de clients et le palier `e2e`.
- Fichiers de départ : `inventaire-restes.tsv`, `src/RacingGame.Physics.Headless/Registres/MateriauxNativeChecks.cs` (`MateriauxNativeChecks.Register`), `OptionsAndLinkChecks.cs`, `SlopeSkyChecks.cs`, `RubberSurfaceChecks.cs`, `src/RacingGame.Physics.Headless/GardeFousScenarios.cs` (`GardeFousScenarios.Verify`), `LinkScenarios.cs`, `ReferenceClientScenarios.cs`, `HoteReferenceScenarios.cs`, `src/RacingGame.Harness/NativeHostScenarios.cs` (`NativeHostScenarios`), `tests/RacingGame.Reference.Tests/RacingGame.Reference.Tests.csproj` (modèle), `tests/ProjectGraph.props`, `tools/test.ps1` (`Invoke-Headless`, palier `godot`/`unreal`). Le sous-agent ne cherche rien d'autre.
- **À faire** :
  1. projet et solution `tests/e2e.slnf` (contrat) ; entrée dans `RacingGame.sln` et `tests/ProjectGraph.props`.
  2. portage des sites : processus, tubes nommés et hôte natif dans une collection non parallèle `Processus` ; noms de tubes et dossiers temporaires uniques (`Guid`), jamais en dur.
  3. `PilotesClientsTests` (deux `Fact`, `Assert.Skip` hors `RG_E2E_CLIENTS=1`, selon le contrat).
  4. `tools/test.ps1` : palier `e2e`, ajouté à `tout` ; `-Only` = filtre.
  5. `tests/README.md` : paragraphe du projet.
- **Ne pas** : changer une assertion ; lancer Godot ni Unreal ; un échec préexistant reçoit `Skip` avec sa raison (contrat de portage).
- **Contrôles** : contrat de portage ; `./tools/test.ps1 -Palier e2e -Only <fragment>` par registre porté (jamais le palier entier) ; relever les sites les plus longs.
- **Critère de sortie** : commit `test(plan 127): projet bout en bout`. Acquis : sites portés par registre, `Skip`, nom exact du palier, durée du plus long test.
