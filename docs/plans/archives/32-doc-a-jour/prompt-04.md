# Prompt 04 — Mode liste du banc et catalogue généré

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-catalogue.md](contrat-catalogue.md).

- **Objectif** : `RG_LIST=1`, `tools/headless-catalogue.ps1` (avec `-Check` et `-NoBuild`), `CATALOGUE.md` généré, et contrôle dans `verify.ps1`.
- **Fichiers de départ** :
  - `src/RacingGame.Physics.Headless/Program.cs` : `onlyFragments` (~l. 80), `CheckFilter.NoMatchMessage` (~l. 667), `Run` (~l. 733) ;
  - `src/RacingGame.Physics.Headless/HeadlessOptions.cs`, seulement pour lire l'usage ;
  - `tools/verify.ps1` : `$env:RG_ONLY = $null` (~l. 83), compilation Release du banc (~l. 90) et `$runs` pour les spéciales (~l. 95-102) ;
  - `tools/README.md`.
- **Garde** : le mode liste ne change rien sans `RG_LIST`. Ne modifier aucun libellé de `Run`. Aucun fichier de production touché.
- **Déterminisme** : générer deux fois de suite et obtenir un fichier identique (comparer les hachages). Le dire dans le compte rendu.
- **Itération** : `RG_ONLY="filtre RG_ONLY"`, puis le banc ; ensuite `RG_LIST=1` avec le même filtre doit lister ce contrôle sans l'exécuter.
- **Validation** : `./tools/headless-catalogue.ps1 -Check` sort à 0, `python -I tools/check_docs.py` aussi, puis `./tools/verify-quick.ps1 -HeadlessOnly`.
- **Compte rendu** : nombre de libellés (suite et chaque spéciale) et durée de la génération.
- **Critère de sortie** : commit `feat(plan 32): prompt 04 catalogue des contrôles`.
