# Règles agents : détails par type de tâche

Lu à la demande depuis `AGENTS.md`. Lire uniquement la section utile.

## Validation

Après une modification, seuls les contrôles qui la concernent tournent :

- Tout C# modifié : `./tools/test.ps1 -Palier unit,architecture`, sans ciblage.
- `src/` ou `tools/` en C# : build des projets touchés, puis les scénarios headless visés par `RG_ONLY` ou `./tools/test.ps1 -Palier headless -Only "<fragment>"` (fragments donnés par `./tools/rg-only-from-diff.ps1`). S'il rend `complet`, choisir à la main les fragments liés à la modification ; `aucun` : pas de scénario.
- Rendu ou interaction Godot : `./tools/test.ps1 -Palier godot -Only <fragment de script>`, ou une capture avant/après.
- Client Unreal : compilation et tests du module touché.
- Documentation ou plans seuls : `./tools/test.ps1 -Palier docs` (`check_docs.py` puis `check_plans.py`). Outils Python : `./tools/test.ps1 -Palier python`.
- `tools/verify.ps1`, `tools/verify-quick.ps1`, les paliers de `tools/test.ps1` sans `-Only` (`headless`, `bench`, `godot`, `unreal`, `tout`) et la suite headless complète : uniquement sur demande explicite de l'utilisateur, jamais en fin de tâche, de prompt ou de plan (modifications comprises).

- Suite headless complète (sur demande) : `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles content/vehicles` (tous circuits, parallélisée par contrôle). Ciblage : `$env:RG_ONLY="<fragment>|<autre>"`; `./tools/rg-only-from-diff.ps1` produit `complet` ou `aucun` si la carte ne permet pas de choisir. Aucun contrôle retenu est un échec.
- Banc : projet `tests/RacingGame.Bench` (`./tools/test.ps1 -Palier bench -Only <fragment>`), un contrôle à la fois, machine au repos et aucune autre charge. Son verdict est propre à la machine ; un seuil non tenu donne `AVERT`, sans échec, mais un `FAIL` échoue. Pour les contrôles Godot, voir `tests/godot/verify_*.gd`.
- La suite bloquante est déterministe à commit et SDK identiques ; preuve réduite dans `src/RacingGame.Physics.Headless/README.md`, « Déterminisme et preuve ». Les écarts d'instructions `isa` et empreintes solveur restent ouverts.
- Paramètres et emplacement Godot : `tools/README.md` ; chemin par défaut `Godot_exe/Godot_v4.7.2-stable_mono_win64_console.exe`, sinon `RACINGGAME_GODOT` ou `-GodotPath`. Unreal absent donne une validation partielle (`AVERT`).

## Scénarios et seuils

- Un comportement nouveau ou corrigé se prouve par un test xUnit sous `tests/` (unitaire ou d'architecture), jamais par un nouveau contrôle de la suite headless, qui reste gelée (`gel.txt`) jusqu'à sa suppression au plan 3. Un test n'est ajouté que pour un comportement non couvert.
- Un test unitaire n'utilise ni circuit, ni processus, ni horloge, ni état statique mutable ; une mesure d'allocation va dans la collection `Allocations` (non parallèle).
- `RacingGame.Physics.Headless` couvre règles de conduite, physique, chrono, profils, traitement du retour de force. Physique : pas fixe, entrées reproductibles, tolérances liées au comportement attendu.
- Interactions Godot : scripts `tests/godot/verify_*.gd`.
- Contrôles : tout `Run` est un invariant (déterminisme, contrats, architecture, formules) ; l'empreinte (`solver-m1.json`) est régénérée par le prompt qui change le comportement. Un réglage se compare à une bande de `targets/<véhicule>.json` (confiance `estimate` non bloquante) et se lit par `--calibration-report` de `RacingGame.DevTools` (`--strict` : code 1 si une bande bloquante est hors cible). Le contrôle transitoire « calibrage : bandes bloquantes » garde les bandes non `estimate` jusqu'au plan 3. Détails : `src/RacingGame.Physics.Headless/README.md`, section « Rapport de calibrage ».
- Conserver assertions et seuils existants. Changement volontaire d'un comportement vérifié : expliquer et ajuster le scénario.
- Diagnostiquer tout nouvel échec avant de déclarer la validation réussie.
- Un contrôle bloquant ne lit pas l'horloge murale, n'attend pas une durée et n'utilise ni aléa non semé ni culture implicite : temps virtuel (`VirtualClock`, `SteppingClock`), attente d'un état (`HeadlessEnvironment.Until`), graine explicite, `CultureInfo.InvariantCulture`. Le build le vérifie (erreur `RG2009`) ; un fichier ou dossier temporaire se nomme par `HeadlessEnvironment.UniqueName`. Une exception ne s'ajoute qu'à `src/determinisme-adaptateurs.txt` (`Assemblage;Type;raison`), type par type, avec sa raison.
- Une valeur propre à la machine (durée, µs, cadence mesurée, nombre de fils) s'affiche sur une ligne commençant par `~` : elle n'entre pas dans l'empreinte du contrôle.
- Mesure de temps : `Bench(...)`, corps dans un type de banc déclaré dans `src/determinisme-adaptateurs.txt` ; garder à côté un contrôle bloquant de la logique en temps virtuel.
- Doute sur un déterminisme : `./tools/headless-proof.ps1 -Quick` ; écarts : `./tools/compare-headless.ps1`.

## Documentation

- Mettre à jour la doc dans le même changement que la fonctionnalité : `README.md`, `docs/*.md`, README des dossiers touchés, `src/RacingGame.Launcher/README.md` et `SPECIFICATIONS.md` du véhicule.
- Décrire comportement, nouveaux paramètres (rôle, unité, défaut), scénarios ou scripts ajoutés.
- Modifier par sections ciblées.
- La doc décrit l'état actuel. L'historique (ce qui a été retiré, ce qui a changé, les numéros de plan ou de prompt) reste dans les commits et les plans. Pas de lien vers `docs/plans/archives/`.
- Pas de renvoi `fichier:ligne` : on cite le fichier et le symbole.
- Une section vise 800 mots au plus. Au-delà, on la découpe en `###` par sujet.
- Une ligne vise 150 mots au plus. Une cellule de tableau longue devient une liste sous un titre.
- Un fait a une seule source. Les autres documents renvoient par lien vers sa section.
- `python -I tools/check_docs.py` passe après toute modification de doc.

## Worktrees et caches d'import

On travaille dans des emplacements permanents (`RacingGame-slot1`, `-slot2`…) : `./tools/worktree-slot.ps1 -Branch <branche> [-From <base>]` en prend un libre (ou en crée un), `-Release <chemin>` le libère. Leurs caches et leurs sorties de build restent d'une branche à l'autre.

Un worktree neuf reçoit du dépôt principal ses caches d'import : rien à importer de zéro.

- `git worktree add` déclenche le hook de `tools/content/sync-assets.ps1`, qui copie les ressources lourdes, pose les jonctions Godot puis lance `tools/content/seed-caches.ps1`.
- Copié : le cache Godot (`.godot` : `imported/`, UID, shaders, `.import` non suivis de `content/`) et le `Content/` Unreal (`Generated`, `Imported`, `Maps`). Environ 8 Go. Non copié : `Binaries/`, `Intermediate/`, `artifacts/`, `bin/`, `obj/`, produits par les builds.
- Pas d'amorçage automatique en HEAD détaché (fusion) ni dans un worktree de rédaction de plan (branche `plan/*` ou dossier `*-plan-*`). Si un client doit y tourner, ou après un échec : `./tools/content/seed-caches.ps1 -Target <worktree>`.
- Un cache déjà présent n'est jamais touché. Pour repartir du dépôt principal, supprimer `.godot/imported` ou `Content/Maps` et `Content/Imported`, puis relancer le script.
- Copies simples, jamais de jonction ni de lien vers un cache commun : deux arbres ou deux éditeurs écriraient les mêmes fichiers.

### Après l'amorçage

- Godot : lancer l'import (`-ImportAssets`, ou la console Godot avec `--headless --import`). Il compare chaque source et ne retraite que ce qui diffère.
- Unreal : `./tools/unreal/prepare.ps1` (build compris) ne réimporte que les voitures et spéciales absentes ou périmées.

### Fraîcheur des imports Unreal

- `tools/unreal/rg_stamp.py` calcule une empreinte par spéciale et par voiture : scripts d'import (`import_content.py` et les `rg_*.py` qu'il importe), description publiée par l'hôte, assets binaires de `content/`.
- `import-content.ps1` l'écrit dans `Content/Imported/Stamps/` après un import réussi ; `prepare.ps1` réimporte quand elle manque ou diffère.
- Un script d'import lit un nouveau type de fichier de `content/` directement : ajouter son extension à `ASSETS` dans `rg_stamp.py`, sinon son changement passe inaperçu.
- Ne jamais écrire une empreinte à la main pour éviter un import.

### Tenir le dépôt principal à jour

La copie vaut ce que valent les caches du dépôt principal. Après une fusion qui touche `content/` ou les scripts d'import, y lancer l'import Godot et `./tools/unreal/prepare.ps1`, éditeurs fermés.

## Sorties de diagnostic

- Écrire traces et rendus dans `artifacts/<nom-de-tâche>/`. Ne jamais les relire en entier ; rapporter les chiffres clés.

## Outils réutilisables

- Scripts dans `tools/`, indexés par `tools/README.md`. Vérifier l'existant avant d'écrire un script ponctuel (importeur Assetto Corsa dans `tools/content/assetto_corsa/`, toolkit GLB).
- Un script réutilisable se range dans `tools/` et s'ajoute à l'index.
