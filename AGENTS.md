# Travailler sur RacingGame

Fait foi pour tous les agents. `CLAUDE.md` l'importe et ajoute les règles propres à Claude Code.

## Lecture

- Code utile : `src/` (projets `RacingGame.*`), `tests/` et `tools/`. Données de jeu (véhicules, spéciales, surfaces, végétation) : `content/` ; `src/clients/RacingGame.Client.Godot/{vehicles,stages,surfaces,vegetation}` sont des jonctions vers `content/` (`tools/content/link-content.ps1`), à ne pas parcourir deux fois.
- Dossiers et fichiers volumineux ou binaires (`artifacts/`, `.vs/`, `fmod/`, `Godot_exe/`, `ressources/`, `bin/`, `obj/`, `docs/plans/archives/`, `.csv`, `.log`, `.glb`, `.blend`, `.exe`, `.dll`) : bloqués par `.claude/settings.json`. Autres agents : ne pas les parcourir et les exclure des recherches. Trace CSV : script qui n'affiche que les résultats.
- grep/rg d'abord, puis lecture par plages (`offset`, `limit`). `README.md` et `docs/*.md` : titres par grep, puis section utile.
- Ne pas résumer le dépôt : `docs/ARCHITECTURE.md` et les README font foi.
- Information manquante (chemin Godot, véhicule, circuit) : question courte plutôt qu'exploration.

## Économie

- Une tâche = une session ; `/clear` entre deux tâches.
- Ne pas relire après un `Edit` réussi. Filtrer les sorties (`Select-String`, `-Tail`, code de retour).

## Modifications

- Ciblées : jamais de réécriture d'un fichier entier pour une retouche.
- Avant de modifier le jeu : énoncer le résultat attendu et les comportements existants touchés.
- Respecter la section « Règles » de `docs/ARCHITECTURE.md` ; le palier `architecture` (`tests/RacingGame.Architecture.Tests`, `tests/RacingGame.Analyzers.Tests`) en vérifie une partie.
- Client : lire uniquement le contrat de frontière ; toute donnée manquante s'y ajoute, jamais par accès direct aux couches internes. Le contrat ne porte pas de logique, ses membres publics respectent `RG1003`, et les clients ne réfléchissent ni ne chargent de code natif. Détails et contrôles : `docs/ARCHITECTURE.md`, « Frontière client » et « Règles ».
- Dashboard : jamais de classe ni de logique d'écran propre à un véhicule. Il se décrit en JSON dans `content/vehicles/<véhicule>/vehicle.json` selon `content/vehicles/vehicle.schema.json`, et les deux clients (Godot, Unreal) l'interprètent sans code spécifique ; un besoin manquant étend le schéma générique et le contrat de frontière.
- Présentation : une formule ou constante utile à deux clients se calcule dans le cœur et se publie (vue, description de scène ou constante du contrat), jamais recopiée d'un client à l'autre ni portée « à l'identique ». Contrôles « frontière : aucun client ne cite l'autre », « frontière : formules en double », « client Unreal sans règle » et « client Godot sans fichier de contenu » ; détails : `docs/ARCHITECTURE.md`, « Frontière client ».
- Échec après changement : vérifier s'il est préexistant (`git stash`) ; si oui, le signaler sans le corriger.
- Correctif : reproduire le bug par un test qui échoue avant et réussit après.

## Validation

**Après toute modification en C# : `./tools/test.ps1 -Palier unit,architecture` (moins de 10 s hors build, ordre aléatoire, graine affichée), sans ciblage. Avant une fusion : `-Palier reference` (courses de référence, invariants, déterminisme, moins de 2 min), et `-Palier e2e` si l'hôte natif, le client de référence ou le lien sont touchés. Le reste (`bench`, `godot`, `unreal`) se lance à la demande. Ne jamais lancer `./tools/verify.ps1`, `./tools/verify-quick.ps1` ni `-Palier tout` sans demande explicite de l'utilisateur**, y compris en fin de tâche, en fin de prompt de plan, en fin de plan ou avant archivage. Valider une fois, sans répéter un contrôle identique, et dire ce qui n'a pas été vérifié. Choix des contrôles : `docs/regles-agents.md`, « Validation ».

Banc obligatoire (`./tools/test.ps1 -Palier bench`) après une modification de la boucle temps réel, du FFB, de DirectInput ou du coût du pas ; signaler tout `AVERT` de cadence et le confirmer au repos. Rendu, caméra et FFB matériel se contrôlent en jeu. Avant de proposer un essai Unreal, lancer `./tools/unreal/prepare.ps1`. Les fréquences temps réel par défaut sont impératives : corriger l'écart à la source, jamais en élargissant une tolérance. Détails de ciblage et banc : `docs/regles-agents.md`, section « Validation ».

## Selon la tâche (lire `docs/regles-agents.md`, section concernée)

Validation ciblée ou mesure · Scénarios et seuils · Documentation · Worktrees et caches d'import · Sorties de diagnostic · Outils réutilisables.

Écran de bord d'un véhicule : `docs/dashboards-guide.md` (tout en JSON, aucun code propre à une voiture).

Worktree neuf : les caches d'import Godot et Unreal sont copiés du dépôt principal à sa création. Ne pas lancer d'import forcé (`prepare.ps1 -Force`, suppression de `.godot` ou `Content/`) sans raison constatée.

## Plans (`docs/plans/`)

- Exécuter un prompt : index du plan, fichier du prompt et `contrat-*.md` cités, rien d'autre.
- Créer, clore, archiver, commits de plan, fin de prompt : `docs/plans/README.md`.

## Compte rendu

5 lignes max : fichiers touchés ; chiffres clés ; contrôles et résultats (échecs compris) ; vérifications restantes ; docs mises à jour ou « aucun » ; écarts au plan. Ni rappel de la demande, ni récapitulatif, ni code recopié.
