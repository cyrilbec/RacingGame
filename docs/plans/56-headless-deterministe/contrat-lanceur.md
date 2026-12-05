# Contrat — lanceur de la suite headless

Lu par les prompts 04, 07, 08, 09. Codé au prompt 01 : `src/RacingGame.Physics.Headless/Runner/` (`CheckRegistry.cs`, `SuiteRunner.cs`, `HeadlessEnvironment.cs`). Un prompt peut ajouter, pas renommer.

## Registre

- `Program.cs` déclare chaque contrôle une fois : `Run(nom, corps)` (bloquant), `RunTuned(nom, corps)` (chantier de calibrage, verdict `ECART` possible), `Bench(nom, corps)` (banc). `CheckRegistry` refuse un libellé en double.
- Circuits : un contrôle `"<id> : franchissements chronométrés et rejeu de la spéciale"` par dossier de circuit portant `stage.json` (découverts, tri ordinal) ; les contrôles propres à Imola gardent leurs libellés. `--stage <id>` ne garde que ceux du circuit.
- `RunIsolated`, `RG_SHARD` et le suffixe « mesuré seul, hors lot parallel » n'existent plus.

## Commandes

| Commande (depuis la racine) | Effet |
|---|---|
| `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles content/vehicles` | suite bloquante complète (tous circuits), parallèle |
| même commande + `--bench` | banc de mesure, un contrôle à la fois, verdict propre à la machine |
| `dotnet <dll> --vehicles content/vehicles --run-check "<libellé exact>"` | processus d'un contrôle (usage interne du lanceur) |

Code de retour : 0 si aucun `FAIL`, 1 sinon (`ECART` et `AVERT` ne font pas échouer ; aucun contrôle retenu reste un `FAIL`) ; 2 pour un argument ou un libellé inconnu.

## Variables

| Variable | Effet |
|---|---|
| `RG_ONLY`, `RG_SKIP` | fragments séparés par `|` (`CheckFilter`) ; aucun contrôle retenu = `FAIL` |
| `RG_LIST=1` | `LIST  <libellé>` par contrôle retenu, rien n'est exécuté |
| `RG_JOBS` | processus simultanés ; défaut `Environment.ProcessorCount` ; `0` = tout dans le processus courant (débogage) ; banc : toujours 1 |
| `RG_ORDER` | vide = plus longs d'abord (durées de la passe précédente) ; `declaration` ; `reverse` ; `shuffle` ou `shuffle:<graine>` (graine affichée) |
| `RG_RESULTS` | chemin du fichier de résultats ; défaut `<bin>/headless-runs/last.tsv` (`last-bench.tsv` au banc) |
| `RG_GUARD_SECONDS` | délai de garde par processus, défaut 1 800 s ; dépassé = `FAIL`, arbre de processus tué |
| `RG_CULTURE` | culture imposée au processus (preuve) ; défaut : culture invariante (`HeadlessEnvironment.Apply`) |

Le lanceur retire ses variables de l'environnement des processus de contrôle.

## Sorties

- Par contrôle, à la fin de son processus : sa sortie, puis `<VERDICT> [<s> s] <libellé>[: message]`, verdict `PASS`, `FAIL`, `ECART` ou `AVERT` (banc seulement : seuil non tenu, `BenchThresholdException` ; toute autre exception, un processus planté ou sans verdict restent `FAIL`).
- En tête : `== <titre> : N contrôle(s), J processus à la fois, ordre X, culture Y ==`. En fin : `DUREE  [<s> s] <titre> : N contrôle(s), cumul C s`, `Résultats : <chemin>`, la liste des `FAIL`, `ECARTS : n` en mode chantier, au banc, `AVERT  <libellé> : <message>` par seuil non tenu puis `AVERT  banc : n avertissement(s) …` ; enfin `Tous les contrôles headless ont réussi.` (ou `… du banc …`, ou `Banc terminé sans échec.` avec des AVERT) ou `<n> contrôle(s) en échec.`
- Fichier de résultats (UTF-8 sans BOM) : lignes `#` d'en-tête (titre, nombre, processus, ordre, culture, processeurs), puis `verdict<TAB>empreinte<TAB>secondes<TAB>libellé`, tri ordinal des libellés.
- Empreinte : 16 premiers caractères hexadécimaux du SHA-256 de verdict, message et lignes de sortie, après retrait des lignes commençant (espaces ôtés) par `~`, des séparateurs entre deux chiffres (`.` `,` espace insécable) et remplacement de `−` par `-` ; la place du signe `%` est ramenée à `12%`. GC concurrente désactivée dans le projet du banc (mesures d'allocation exactes), réactivée par `DOTNET_gcConcurrent=1` pour les processus `--bench`. **Toute valeur propre à la machine (durée, µs, cadence mesurée, nombre de threads) s'affiche sur une ligne `~`.**
- `<bin>/headless-durations.tsv` : `secondes<TAB>libellé`, réécrit à chaque passe ; ne sert qu'à l'ordre de lancement, jamais à un verdict.

## Environnement des contrôles

- `HeadlessEnvironment.Apply()` en tête de `Program.cs` : culture invariante (ou `RG_CULTURE`) pour `CurrentCulture`, `CurrentUICulture` et les fils par défaut.
- `HeadlessEnvironment.Guard` (60 s) et `HeadlessEnvironment.Until(condition, message)` : attente d'un état, jamais d'une durée ; dépassement = exception.
