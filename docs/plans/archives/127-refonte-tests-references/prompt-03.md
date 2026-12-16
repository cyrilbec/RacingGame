# Prompt 03 — Enregistrement et comparaison des courses de référence

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-reference.md](contrat-reference.md).

- **Objectif** : implémenter les types du contrat pour faire passer les tests du prompt 02, ajouter la commande d'enregistrement, l'enveloppe `tools/references.ps1` et le palier `reference` de `tools/test.ps1`.
- Fichiers de départ : `src/RacingGame.Harness/References/` (squelettes du prompt 02 : ReferenceFile, ReferenceComparer, ReferenceRecorder, ReferenceCatalog, JournalCheck), `tests/RacingGame.Reference.Tests/` (tests écrits), `src/RacingGame.DevTools/Program.cs` et `DevToolsOptions.cs` (voir comment `--write-session` est dispatché, avec `SessionWriter`), `src/RacingGame.DevTools/README.md`, `tools/test.ps1` (palier `unit` : modèle du palier `reference` ; ValidateSet, `tout`, `-Only`), `src/RacingGame.Physics/Contracts/PhysicsTelemetry.cs` (`PhysicsTelemetry`, `WheelTelemetry.NormalLoadNewtons`). Le sous-agent ne cherche rien d'autre.
- **À faire** :
  1. `ReferenceFile.Read/Write/Sha256`, `ReferenceComparer.Compare/Format`, `ReferenceRecorder` (échantillonnage tous les `hz / sampleHz` pas, déroulé du lacet, canaux par défaut du tableau de tolérances), `JournalCheck.Verify`, selon le contrat, sans élargir une tolérance ni changer un test.
  2. `RacingGame.DevTools` : mode `--reference-record <id|all> --justification "<texte>"` (code 2 sans justification de 15 caractères au moins), qui écrit `Data/<id>.rgref` et le journal ; README de DevTools mis à jour.
  3. `tools/references.ps1 -Record <id|all> -Justification <texte>` : build Release de DevTools puis appel de sa dll.
  4. `tools/test.ps1` : palier `reference` (`dotnet test tests/reference.slnf -c Release`, `-Only` = `--filter "FullyQualifiedName~<fragment>"`, graine et ligne `DUREE` comme `unit`), ajouté à `tout` avec `unit` et `architecture`.
- **Ne pas modifier** : `ComparateurTests`, `FichierTests`, `JournalTests`, `CourseConformeTests` ni leurs valeurs ; un test faux = `Bloqué (échec : …)`.
- **Contrôles** : `./tools/test.ps1 -Palier reference` (le catalogue est vide : tout passe, un test ignoré) ; `./tools/test.ps1 -Palier unit,architecture -Only Socle` (PowerShell : `-Command "& './tools/test.ps1' -Palier unit,architecture -Only Socle"`) ; build Release de `RacingGame.DevTools` ; `python -I tools/check_plans.py`.
- **Critère de sortie** : commit `feat(plan 127): enregistrement et comparaison des courses de référence`. Acquis : nombre de tests passés, signature de la commande `tools/references.ps1`, nom exact du palier.
