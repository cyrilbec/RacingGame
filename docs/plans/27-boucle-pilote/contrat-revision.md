# Contrat — révision du solveur

Lu par le prompt 05.

- `public static class SolverRevision { public const int Current = 1; }` dans `src/RacingGame.Physics/Contracts/SolverRevision.cs`.
- `fingerprints/solver.json` reçoit une clé racine `"solverRevision": 1`. `schema` passe à 2.
- **`SolverFingerprintScenarios.Verify`** (comparaison ~l.116-131) :
  - si `solverRevision` du fichier ≠ `SolverRevision.Current`, échec : « révision du solveur : référence N, code M ; régénérer avec --update-fingerprints ».
  - si un `sha256` diffère à révision égale, échec existant, plus la ligne « incrémenter SolverRevision.Current si le changement est voulu ».
- **`--update-fingerprints`** (`Write`, ~l.214) :
  - refuse d'écrire si des empreintes changent alors que `SolverRevision.Current` égale la révision du fichier. Échec : « les empreintes changent : incrémenter SolverRevision.Current ».
  - sinon il écrit `solverRevision = Current`.
- `ReplayHeader.CurrentSolverVersion` (`ReplayHeader.cs:44-45`) vaut `SolverRevision.Current.ToString(CultureInfo.InvariantCulture)`. Le format de fichier ne change pas.
- **`ReplayCompatibility.Check`** (`ReplayCompatibility.cs:46-47`) : une version de solveur différente passe de l'avertissement au **refus**, avec le message « le replay a été enregistré avec la révision R du solveur, le jeu utilise la révision C ».
- **Scénarios à mettre à jour dans ce même prompt** (changement voulu) : « Replay : compatibilité (exact, avertissement, refus) » et « frontière : équivalence rejeu et catalogues ». Le cas « version différente » y devient un refus ; les autres attentes ne changent pas.
- Nouveau scénario `révision du solveur : écriture refusée sans incrément` : sur une copie temporaire de `solver.json`, une empreinte modifiée à révision égale fait échouer `Write`.
