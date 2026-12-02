# Contrat — catalogue généré des contrôles headless

Lu par les prompts 04 et 05.

## Mode liste du banc

- Variable `RG_LIST=1` : dans `Run(string name, Action test)` (`src/RacingGame.Physics.Headless/Program.cs`, ~l. 733), juste après le filtre `CheckFilter.Matches`, écrire `LIST  <name>` et revenir sans exécuter, sans incrémenter `executed` ni `runIndex`, et sans tenir compte de `RG_SHARD`.
- Ce mode est lu une fois, à côté de `onlyFragments` (~l. 80) : `bool listOnly = Environment.GetEnvironmentVariable("RG_LIST") == "1";`.
- Sortie du programme en mode liste : code 0. Le message « aucun contrôle retenu » (`CheckFilter.NoMatchMessage`, ~l. 667) ne s'applique pas.
- `RunIsolated` passe par `Run` et liste donc ses contrôles.
- Aucun autre comportement ne change, et le mode n'a aucun effet sans `RG_LIST`.

## Fichier généré

- Chemin : `src/RacingGame.Physics.Headless/CATALOGUE.md`, en UTF-8 sans BOM, fins de ligne `\n`.
- Contenu :
  - `# Catalogue des contrôles headless` ;
  - une ligne « Fichier généré par `tools/headless-catalogue.ps1` ; ne pas modifier à la main. » ;
  - `## Suite` : un `- <libellé>` par ligne `LIST`, dans l'ordre d'exécution, pour l'exécution sans `--stage` ;
  - `## Spéciale <id>` : la même chose pour chaque spéciale livrée de `src/RacingGame.Client/stages/*/stage.json`, par ordre alphabétique d'id.
- Libellé : le texte après `LIST  `, tel quel. On échappe `<` et `>` en `&lt;` et `&gt;`.

## Script `tools/headless-catalogue.ps1`

- `./tools/headless-catalogue.ps1` : compile le banc en Release (comme `verify.ps1`), lance chaque exécution avec `RG_LIST=1`, `RG_ONLY` et `RG_SHARD` vides, puis écrit le fichier.
- `-Check` : génère en mémoire et compare au fichier versionné. En cas de différence, code 1 et message `CATALOGUE.md périmé : lancer ./tools/headless-catalogue.ps1`.
- `tools/verify.ps1` appelle `-Check` après la compilation Release du banc, mais avant les scénarios (`-NoBuild` évite de recompiler). Il remet aussi `$env:RG_LIST = $null`, comme `RG_ONLY`.
- Le script s'ajoute à l'index de `tools/README.md`.
