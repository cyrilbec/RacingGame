# Contrat — scripts de validation et de preuve

Lu par les prompts 08, 09, 11. Scripts PowerShell 5.1, ASCII dans le code (accents seulement dans les chaînes lues par l'utilisateur, comme l'existant), depuis la racine du dépôt.

## `tools/verify.ps1` (étapes headless)

- Remplacer `headless lots` et `headless isoles` (l. ~266-322 : `$heavyChecks`, `$quickSkip`, lots `RG_SHARD`, boucle des circuits, `$expectedIsolated`) par deux étapes :
  - `headless suite` : `dotnet <dll Release> --vehicles <content>/vehicles`, sortie affichée telle quelle, code de retour non nul = échec. Le lanceur parallélise et couvre tous les circuits.
  - `headless banc` : même commande avec `--bench`, **après** la suite, rien d'autre en parallèle. Lancée seulement avec le nouveau commutateur `-Bench` (ou si le diff avec `main`, les modifications non commitées ou les fichiers non suivis touchent `src/RacingGame.Physics/`, `src/RacingGame.Host/`, `src/RacingGame.Session/`, `src/RacingGame.Controls*/`, `src/RacingGame.ForceFeedback/`, `RealtimePhysicsLoop`, `*Benchmark*.cs`, fichiers du dossier `Bench/` du banc). Verdict du banc : un seuil non tenu sort en `AVERT` (une ligne par contrôle, puis leur nombre) sans faire échouer la validation, même avec `-Bench` ; un code non nul (erreur de chargement, processus sans verdict, aucun contrôle retenu) est un échec.
- Le contrôle `sync-assets.ps1 -Check` (l. ~351-352, arrivé de `main` au commit 9533b56, avant les tests Godot) reste tel quel, à sa place.
- Les étapes Godot et Unreal ne tournent plus en même temps que `headless suite` (le lanceur occupe tous les cœurs) : les lancer après elle, comme l'étape « isolés » aujourd'hui.
- `RG_SKIP` de l'appelant reste transmis ; plus aucun saut implicite.

## `tools/verify-quick.ps1`

Inchangé dans son principe ; vérifier que le comptage `^PASS`, les lignes `DUREE  [x s] …` et `ECARTS` lisent la nouvelle sortie (le lanceur écrit `DUREE  [<s> s] suite headless : …`). Afficher en plus la ligne `Résultats : …`.

## `tools/rg-only-from-diff.ps1 -Check`

`RG_LIST=1` suffit (le registre liste aussi `RunTuned` et les circuits) ; lister la suite **et** le banc (`--bench`) ; supprimer l'astuce `RG_SHARD='999999/1000000'`. `CheckFilter.cs` : retirer la mention de `RG_SHARD` (l. 19) et le cas d'essai « lot RG_SHARD vide » (l. 39) s'il n'a plus de sens.

## `tools/compare-headless.ps1` (nouveau)

- `-Reference <tsv>` et `-Candidate <tsv[]>` (ou `-Directory` : compare tous les `*.tsv` au premier par ordre de nom).
- N'affiche que les écarts : `ABSENT`, `NOUVEAU`, `VERDICT <a> -> <b>`, `EMPREINTE <a> -> <b>`, avec le libellé ; puis une ligne `ECARTS <n> (<fichier>)` par candidat. Ignore la colonne des secondes et les lignes `#` (affiche une fois les en-têtes qui diffèrent : processeurs, culture, ordre).
- Code de retour : 0 sans écart, 1 sinon.

## `tools/headless-proof.ps1` (nouveau)

- Compile une fois en Release, puis lance la suite par la dll (pas `dotnet run`), une passe après l'autre, chacune avec `RG_RESULTS=<dossier>/<nom>.tsv`, sortie dans `<nom>.log` ; le dossier par défaut est `artifacts/headless-proof/<date-heure>/`.
- Machine partagée (prompt 09) : `-Jobs <n>` (borne `RG_JOBS` des passes qui ne le fixent pas), `-Burners <n>` (brûleurs de `charge`), `-BelowNormal`.
- Passes (paramètre `-Passes`, défaut : toutes) :

| Nom | Réglage |
|---|---|
| `repos1` … `repos5` | défaut |
| `charge` | un brûleur CPU par processeur logique (processus enfants tués à la fin) pendant la passe |
| `affinite2` | lanceur créé avec l'affinité 2 cœurs (`cmd /c start "" /affinity 3 /b /wait …`, les processus de contrôle en héritent) et `RG_JOBS=2` |
| `jobs1` | `RG_JOBS=1` |
| `fr`, `tr` | `RG_CULTURE=fr-FR`, `RG_CULTURE=tr-TR` |
| `inverse`, `melange` | `RG_ORDER=reverse`, `RG_ORDER=shuffle` (graine relevée dans le journal) |
| `isa` | `DOTNET_EnableAVX512F=0`, `DOTNET_EnableAVX2=0`, `DOTNET_EnableFMA=0` |

- Après chaque passe : `compare-headless.ps1 -Reference repos1.tsv -Candidate <passe>.tsv` ; résumé final d'une ligne par passe (`<nom> : <n> contrôles, <durée> s, <écarts> écart(s)`), code de retour 1 si une passe hors `isa` a un écart.
- `-Quick` : `repos1`, `repos2`, `charge`, `melange` seulement (pour itérer).

## Seconde machine

Commande à documenter (README headless, section preuve) : sur la machine A `./tools/headless-proof.ps1 -Passes repos1`, copier `repos1.tsv` sur la machine B, puis sur B `./tools/headless-proof.ps1 -Passes repos1` et `./tools/compare-headless.ps1 -Reference <tsv de A> -Candidate <tsv de B>` ; même commit, même SDK (`dotnet --version`).
