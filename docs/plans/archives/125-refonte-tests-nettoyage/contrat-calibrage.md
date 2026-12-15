# Contrat — rapport de calibrage et sortie de RunTuned

Lu par le prompt 06.

## Commande

`RacingGame.DevTools --calibration-report [--vehicle <id>] [--strict] [--out <fichier.tsv>]`

- Sans `--vehicle`, le rapport couvre chaque véhicule qui a un fichier `targets/<id>.json`. Le dossier `targets/` et son schéma `targets.schema.json` restent dans Headless ; DevTools les lit par un chemin relatif à la racine du dépôt (dossier courant), et le compte rendu le nomme.
- Lecture des cibles par `CalibrationTargets` (`For`, `Band`, `Blocking`), déplacé dans Harness.
- Pour chaque bande, la mesure vient du code qu'appellent aujourd'hui les corps `RunTuned` et `CalibrationTargetScenarios.Verify`, déplacé selon le contrat des projets.

## Sortie

- Console : une ligne d'en-tête, puis une ligne par bande :
  `<véhicule>  <id>  <libellé>  <mesure> <unité>  [<min> ; <max>]  <écart>  <confiance>  <OK|HORS|HORS-INFO>`
  - `écart` vaut 0 dans la bande, sinon la distance signée à la borne la plus proche.
  - `HORS-INFO` désigne une bande hors cible de confiance `estimate`.
- Nombres en `CultureInfo.InvariantCulture`.
- Dernière ligne : `Bandes : <n>, hors : <h>, hors bloquantes : <b>`.
- `--out` écrit les mêmes colonnes en TSV UTF-8 sans BOM, avec une ligne d'en-tête.
- Code de retour :
  - 0 ;
  - avec `--strict`, 1 si `b > 0` ;
  - 2 en cas d'erreur d'usage.

## Sortie des 32 RunTuned

Pour chaque corps `RunTuned` :
1. Les assertions d'invariant (présence, ordre, finitude, cohérence avec le manifeste ou avec une référence analytique) restent dans un `c.Run` qui **garde le libellé d'origine**.
2. Les comparaisons à une bande ou à une valeur de réglage passent dans le rapport. Une valeur littérale du réglage actuel devient une bande de `targets/<véhicule>.json`, de confiance `derived`, avec la mesure actuelle ±(tolérance du contrôle) et `Source` égal au libellé d'origine.
3. Si rien ne reste d'invariant, le contrôle est retiré, et le compte rendu le liste.

Ensuite :
- `TunedCheck`, `CheckRegistry.RunTuned`, `SuiteContext.RunTuned`, `CheckKind.Tuned`, le verdict `ECART` de `SuiteRunner` et le marqueur `fingerprints/chantier-calibrage.marker` sont supprimés, ainsi que leurs lectures dans `tools/verify.ps1` et `tools/verify-quick.ps1`.
- Contrôle transitoire ajouté dans `RubberSurfaceChecks` : `c.Run("calibrage : bandes bloquantes (rapport strict, toutes les voitures)", …)`. Il appelle le même code que `--calibration-report --strict` et échoue en listant les bandes hors cible bloquantes. Il sera retiré au plan 3, quand les références existeront.

## Docs

- `docs/regles-agents.md`, « Scénarios et seuils » : les puces « Trois classes de contrôles », « Ouvrir un chantier de réglage » et « Fermer le chantier » sont remplacées. La nouvelle puce dit qu'un réglage se compare dans `targets/` et se lit par `--calibration-report`, et que le contrôle bloquant transitoire garde les bandes non `estimate`.
- `src/RacingGame.Physics.Headless/README.md` : la section « Mode chantier » est remplacée par un renvoi vers cette commande.
