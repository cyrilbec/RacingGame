# Travailler sur RacingGame

Ce fichier fait foi pour tous les agents. `CLAUDE.md` l'importe et n'ajoute que les règles propres à Claude Code.

## Périmètre de lecture

- Le code utile est dans `src/` (projets `RacingGame.*`) et `tools/`. Partir de là.
- Ne jamais lister ni parcourir récursivement `artifacts/`, `.git/`, `.vs/`, `.dotnet-home/`, `fmod/`, `Godot_exe/`, `**/bin/`, `**/obj/`, `__pycache__/`. Les exclure de toute recherche.
- Ne jamais ouvrir en entier un `.csv`, `.log`, `.glb`, `.blend`, `.exe` ou `.dll`. Pour une trace CSV : en-tête et quelques lignes, ou un script qui n'affiche que les résultats.
- `README.md` et `docs/*.md` : repérer les titres avec grep, puis lire la section utile. Jamais en entier sauf demande explicite.
- Ne pas ouvrir `docs/plans/archives/` sauf demande explicite.
- Chercher avec grep/rg avant d'ouvrir un fichier ; ne lire que les plages utiles.
- Ne pas résumer le dépôt ni réexpliquer l'architecture : ce fichier, `docs/ARCHITECTURE.md` et les README font foi.
- Si une information manque (chemin Godot, véhicule, circuit), poser une question courte plutôt qu'explorer.

## Économie de tokens

- Une tâche = une session. Entre deux tâches indépendantes, `/clear`. Une conversation longue se résume ou se relance plutôt que de grossir.
- Chercher avant de lire : `grep -n` ou `rg`, puis `Read` par plages (`offset`, `limit`). Ne pas relire un fichier après un `Edit` réussi.
- Filtrer les sorties de commande (`Select-String`, `-Tail`, code de retour) ; ne jamais garder un log entier dans le contexte.
- Une validation identique n'est pas relancée. Itérer avec les scénarios ciblés (`RG_ONLY`) avant la validation de fin.
- Pas de sous-agents sans demande explicite (`CLAUDE.md`). Compte rendu court (section « Compte rendu »).

## Modifications

- Modifications ciblées : ne pas réécrire un fichier entier pour une retouche.
- Avant de modifier le jeu, énoncer le résultat attendu et les comportements existants que la fonctionnalité touche.
- Ne lancer la validation qu'après la modification, sauf demande explicite.
- Si un échec apparaît après changement, vérifier s'il est préexistant (par exemple avec `git stash`) avant de l'attribuer au changement. Le signaler sans le corriger s'il l'est.
- Correctif : reproduire le bug avec un scénario ciblé `RacingGame.Physics.Headless` qui échoue avant le correctif et réussit après.

## Scénarios et seuils

- Ajouter ou compléter un scénario quand un comportement nouveau ou corrigé échappe aux assertions existantes.
- `RacingGame.Physics.Headless` couvre les règles de conduite, la physique, le chrono, les profils et le traitement du retour de force. Pour la physique : pas fixe, entrées reproductibles, tolérances liées au comportement attendu.
- Les interactions Godot passent par les scripts `tools/verify_*.gd`.
- Conserver les assertions et les seuils qui couvrent les comportements existants. Si un comportement vérifié change volontairement, expliquer le changement attendu et ajuster le scénario.
- Diagnostiquer tout nouvel échec avant de déclarer la validation réussie.

## Validation

- Itération : ne lancer que les scénarios concernés. Pour un prompt de plan, `$env:RG_ONLY="<fragment du libellé>"` avec `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles src/RacingGame.Client/vehicles`. Pour le reste, `./tools/verify-quick.ps1 -HeadlessOnly`.
- Fin de prompt de plan ou de modification : `./tools/verify-quick.ps1 -HeadlessOnly`.
- Fin de tâche, ou dernier prompt d'un plan : `./tools/verify-quick.ps1` complet, depuis la racine du dépôt. Ajouter `-ImportAssets` si des ressources restent à importer dans Godot. Le chemin de Godot est dans `RACINGGAME_GODOT` ou passé par `-GodotPath` (exécutable console de Godot .NET 4.7.2).
- Si Godot est indisponible, `-HeadlessOnly` donne une validation partielle : le dire dans le compte rendu.
- Ne pas relancer une validation identique si rien n'a changé.
- Pour le rendu, la caméra ou le retour de force matériel : contrôler le comportement en jeu et lister les essais restant à faire sur le matériel concerné.

## Documentation

- Mettre à jour la documentation dans le même changement qui livre la fonctionnalité, pas en fin de chantier. Concernés : `README.md`, `docs/*.md`, README des projets et dossiers touchés (par exemple `src/RacingGame.Client/vehicles/README.md`, `src/RacingGame.Physics/README.md`, `src/RacingGame.Physics.Headless/README.md`), `controls.md` et `SPECIFICATIONS.md` des véhicules.
- Décrire le comportement, les nouveaux paramètres (rôle, unité, valeur par défaut) et les scénarios ou scripts de vérification ajoutés.
- Modifier par sections ciblées, sans réécrire le fichier.

## Plans (`docs/plans/`)

- Un plan est un dossier `docs/plans/NN-<chantier>/`. `NN` à deux chiffres, unique, attribué à la création et jamais réutilisé ; `<chantier>` en minuscules sans espaces. L'archive garde le même nom. Partir de `docs/plans/_modele/`. Trois sortes de fichiers :
  - `index.md`, lu par chaque prompt : ligne `Orchestrateur`, objectif (2 lignes au plus), prompt de lancement, règles communes, contrats figés, acquis, liste des prompts ;
  - `contexte.md`, pour concevoir le plan : faits établis, constats, décisions, suite. Jamais lu par un prompt ;
  - `prompt-NN.md`, un par prompt : titre `# Prompt 03 — Titre`, ligne `Modèle` juste dessous, puis le corps.
- Lecture : l'index et le fichier du prompt en cours, rien d'autre. Ne lire ni les autres prompts, ni `contexte.md`, ni les archives.
- Prompts numérotés `Prompt 01`, `Prompt 02`, etc. Un numéro ne change jamais une fois attribué. La section `## Prompts` de l'index les liste dans l'ordre d'exécution, qui peut différer de l'ordre des numéros : `- [Prompt 03 — Titre](prompt-03.md) — À faire`, suivi au besoin de `— <vague, dépendances>`.
- Le statut n'existe que dans cette liste : `À faire` ou `Fait`. Quand le prompt est terminé et validé, sa ligne passe à `Fait` et la section « Acquis » de l'index reçoit 1 à 3 lignes : ce que les prompts suivants doivent savoir (fichiers créés, valeurs mesurées, écart au plan). Un prompt qui n'est plus voulu est retiré, avec la raison dans les décisions de `contexte.md`.
- Contrats figés : une fois codé, un contrat est remplacé par un lien vers son fichier source et une ligne de résumé.
- L'index commence, juste après son titre, par `Orchestrateur : aucun (une session par prompt)` (par défaut : chaque prompt dans une nouvelle session, lancée avec le prompt de lancement) ou par `Orchestrateur : <modèle>, thinking <niveau>` quand des sous-agents exécutent des prompts en parallèle.
- Chaque prompt précise sous son titre une ligne `Modèle : <modèle>, thinking <niveau>` (par exemple `Modèle : Haiku, thinking low`). `<modèle>` : Haiku, Sonnet ou Opus (version facultative). `<niveau>` : low, medium, high, xhigh ou max. Choisir le moins coûteux suffisant : Haiku pour le mécanique, Sonnet pour le code délicat, Opus seulement avec une justification écrite sur la même ligne. Le modèle peut être ajusté tant que le prompt est `À faire`.
- Prompt de lancement : 2 lignes au plus, à coller tel quel dans une nouvelle session après avoir réglé `/model` selon la ligne `Modèle` du prompt. Si la session bute deux fois sur le même point, monter d'un cran l'effort, puis le modèle.
- Règles communes : 5 lignes au plus, uniquement ce qui est propre au chantier. Elles ne recopient pas ce fichier.
- Les plans antérieurs en un seul fichier (`NN-<chantier>.md`) restent valides jusqu'à leur archivage ; ne pas les convertir en cours d'exécution.
- Vérifier la structure avant chaque commit de plan : `python -I tools/check_plans.py` (code de retour non nul en cas d'erreur).
- Branche dédiée : avant le premier prompt, tirer une branche `feature/<chantier>` depuis `main` à jour (ou reprendre celle du plan si elle existe déjà). Tous les commits du plan vont sur cette branche, jamais directement sur `main`.
- Commits intermédiaires autorisés à la fin de chaque prompt, sur la branche de feature, avec des chemins explicites.
- Checklist de fin de plan, dans l'ordre :
  1. Tous les prompts sont `Fait`, `tools/check_plans.py` ne signale aucune erreur, et `./tools/verify-quick.ps1` complet est passé.
  2. `git mv` du dossier du plan vers `docs/plans/archives/`, liens qui le citent corrigés. Ne jamais archiver un plan partiellement fait.
  3. Demander à l'utilisateur de tester la branche en jeu, en indiquant quoi tester et comment la lancer.
  4. Merger vers `main` (`git merge --no-ff feature/<chantier>` depuis `main`) seulement après son accord explicite. Si l'utilisateur demande des corrections, les faire sur la branche et reprendre à l'étape 3.

## Sorties de diagnostic

- Écrire les nouveaux artefacts (traces, rendus) dans `artifacts/<nom-de-tâche>/`.
- Ne jamais les relire en entier ; rapporter seulement les chiffres clés.

## Outils réutilisables

- Les scripts de développement sont dans `tools/`, indexés par `tools/README.md`. Avant d'écrire un script ponctuel, vérifier s'il en existe un (importeur de circuits et spéciales Assetto Corsa dans `tools/assetto_corsa/`, toolkit GLB).
- Un script réutilisable se range dans `tools/` et s'ajoute à l'index.

## Compte rendu

- Bref, 5 lignes au plus sauf demande contraire.
- Contenu : fichiers touchés ; chiffres clés ; contrôles exécutés et leurs résultats, échecs compris ; vérifications restantes (essais matériels inclus) ; documents mis à jour, ou « aucun » ; écarts par rapport au plan, s'il y en a.
- Pas de rappel de la demande, pas de récapitulatif des étapes, pas de code recopié.
