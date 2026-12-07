# Travailler sur RacingGame

Fait foi pour tous les agents. `CLAUDE.md` l'importe et ajoute les règles propres à Claude Code.

## Lecture

- Code utile : `src/` (projets `RacingGame.*`) et `tools/`. Données de jeu (véhicules, spéciales, surfaces, végétation) : `content/` ; `src/clients/RacingGame.Client.Godot/{vehicles,stages,surfaces,vegetation}` sont des jonctions vers `content/` (`tools/content/link-content.ps1`), à ne pas parcourir deux fois.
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
- Respecter la section « Règles » de `docs/ARCHITECTURE.md` ; le scénario headless « architecture » en vérifie une partie.
- Client : aucune lecture hors de `RacingGame.Host.Contract` (`FrameView`, `HostBuffers`, `SessionInfo`, commandes, interfaces de l'hôte). Règle stricte, vérifiée par les scénarios « frontière » (`docs/ARCHITECTURE.md`, « Frontière client »). Une donnée manquante s'ajoute au contrat de frontière, jamais par un accès direct à `Physics`, `Session`, `Frontend`, `Controls`, `ForceFeedback` ou `Audio`. Le contrat est `RacingGame.Host.Contract` seul : il ne porte pas de logique (`RG1005`), chaque membre d'interface publique a son `[NativeExport]` (`RG1003`), et les clients ne réfléchissent ni ne chargent de code natif (garde-fous de compilation G1-G7, `docs/ARCHITECTURE.md`, « Règles »).
- Échec après changement : vérifier s'il est préexistant (`git stash`) ; si oui, le signaler sans le corriger.
- Correctif : reproduire le bug par un scénario `RacingGame.Physics.Headless` qui échoue avant et réussit après.

## Validation

Seulement après modification, jamais deux fois à l'identique.
- `./tools/verify-quick.ps1` (complet ou `-HeadlessOnly`) est facultatif partout où il est cité ci-dessous : les contrôles ciblés suffisent (`RG_ONLY`, script `verify_*.gd` concerné). Non lancé : l'indiquer dans le compte rendu.
- Suite headless : `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles content/vehicles` ; parallèle par elle-même (un processus par contrôle), tous circuits compris, ~150 s. Ciblée : `$env:RG_ONLY="<fragment>|<autre>"` (aucun contrôle retenu = échec) ; fragments non donnés par le prompt : `./tools/rg-only-from-diff.ps1` (`complet` → suite complète, `aucun` → rien).
- La suite bloquante est déterministe à commit et SDK identiques : aucun verdict ne dépend de l'horloge ni de la charge (preuve réduite, section « Déterminisme et preuve » de `src/RacingGame.Physics.Headless/README.md`). Les jeux d'instructions restent ouverts (écarts `isa`, empreintes du solveur comprises, non corrigés). Mesure de temps réel ou de coût : banc seulement (même commande avec `--bench`, un contrôle à la fois, rien d'autre sur la machine, verdict propre à la machine). Banc **obligatoire** après une modification de la boucle temps réel, du FFB, des contrôles DirectInput ou du coût du pas (`RacingGame.Physics`, `RacingGame.Session`, `RacingGame.Host`, `RacingGame.Controls*`, `RacingGame.ForceFeedback`) ; un seuil non tenu y sort en `AVERT`, sans code d'échec : un `AVERT` de cadence se signale dans le compte rendu et se confirme sur machine au repos (un `FAIL` du banc reste un échec).
- Fin de prompt d'un plan : scénarios ciblés (`RG_ONLY` ou `rg-only-from-diff.ps1`) ; la suite complète est assez rapide pour la fin de toute modification hors plan. Fin de modification hors plan : `./tools/verify-quick.ps1 -HeadlessOnly` (sortie déjà réduite aux échecs). Une régression se corrige dans le prompt qui l'a causée. Godot complet : dernier prompt seulement.
- Dernier prompt d'un plan : uniquement finalisation, validations et corrections éventuelles (pas de nouvelle fonctionnalité). Il lance la suite headless complète et `./tools/verify-quick.ps1` complet depuis la racine ; en cas d'échec, corriger (escalade bornée dans `.claude/skills/launch-plan/SKILL.md`). `-ImportAssets` si des ressources restent à importer.
- Fin de tâche hors plan : `./tools/verify-quick.ps1` complet depuis la racine ; `-ImportAssets` si des ressources restent à importer. Godot : console Godot .NET 4.7.2 dans `Godot_exe\Godot_v4.7.2-stable_mono_win64_console.exe` (chemin par défaut, pas besoin de le fournir) ; `RACINGGAME_GODOT` ou `-GodotPath` seulement pour un autre emplacement. Godot indisponible : validation partielle (`-HeadlessOnly`), à signaler.
- Choix du client : `./tools/verify-quick.ps1 -Client godot|unreal|all` (défaut `godot`). `unreal` et `all` lancent les contrôles Unreal ; Unreal absent : validation Unreal partielle signalée (`AVERT`), sans échec.
- Rendu, caméra, retour de force matériel : contrôler en jeu et lister les essais matériels restants.
- Essai en jeu Unreal proposé à l'utilisateur (surtout depuis un worktree : `Content/` et les binaires lui sont propres) : lancer d'abord `./tools/unreal/prepare.ps1`, qui doit finir sans rien d'absent ni de périmé ; ne jamais demander l'essai avant.
- Fréquences par défaut des moteurs temps réel (physique 1000 Hz, FFB 360 Hz, etc.) : impératives. Un écart de cadence se corrige à la source (code ou mesure biaisée), jamais en élargissant une tolérance. La suite vérifie leur configuration et le cadencement en temps virtuel ; la cadence tenue se mesure au banc, aux mêmes seuils.

## Selon la tâche (lire `docs/regles-agents.md`, section concernée)

Scénarios et seuils · Documentation · Worktrees et caches d'import · Sorties de diagnostic · Outils réutilisables.

Worktree neuf : les caches d'import Godot et Unreal sont copiés du dépôt principal à sa création. Ne pas lancer d'import forcé (`prepare.ps1 -Force`, suppression de `.godot` ou `Content/`) sans raison constatée.

## Plans (`docs/plans/`)

- Exécuter un prompt : index du plan, fichier du prompt et `contrat-*.md` cités, rien d'autre.
- Créer, clore, archiver, commits de plan, fin de prompt : `docs/plans/README.md`.

## Compte rendu

5 lignes max : fichiers touchés ; chiffres clés ; contrôles et résultats (échecs compris) ; vérifications restantes ; docs mises à jour ou « aucun » ; écarts au plan. Ni rappel de la demande, ni récapitulatif, ni code recopié.
