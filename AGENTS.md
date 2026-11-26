# Travailler sur RacingGame

## Vérification des modifications

- Avant de modifier le jeu, préciser le résultat attendu et les comportements existants que la fonctionnalité touche. Ne pas lancer `verify.ps1` avant la modification : n’exécuter la validation qu’après, sauf demande explicite. Si un échec apparaît ensuite, vérifier s’il est préexistant (par exemple avec `git stash`) avant de l’attribuer au changement. Pour un correctif, reproduire le bug avec un scénario ciblé (`RacingGame.Physics.Headless`) qui échoue avant le correctif et réussit après, sans relancer toute la validation.
- Ajouter ou compléter un scénario lorsqu’un comportement nouveau ou corrigé échappe aux assertions existantes. Réutiliser `RacingGame.Physics.Headless` pour les règles de conduite, la physique, le chrono, les profils et le traitement du retour de force. Pour la physique, préférer un pas fixe, des entrées reproductibles et des tolérances liées au comportement attendu. Réutiliser les scripts `tools/verify_*.gd` pour les interactions Godot.
- Avant de déclarer une modification du jeu terminée, exécuter la validation complète depuis la racine du dépôt avec `./tools/verify.ps1 -GodotPath 'C:/chemin/vers/Godot_mono_win64_console.exe'`. Utiliser l’exécutable console de Godot .NET 4.7.2, indiqué aussi par la variable `RACINGGAME_GODOT`. Ajouter `-ImportAssets` si le projet ou les ressources modifiées restent à importer dans Godot. Le mode `./tools/verify.ps1 -HeadlessOnly` permet une validation partielle si Godot est indisponible.
- Conserver les assertions et les seuils couvrant les comportements existants. Si le changement demandé modifie un comportement vérifié, expliquer le changement attendu et l’ajustement du scénario. Diagnostiquer tout nouvel échec avant de déclarer la validation réussie.
- Indiquer dans le compte rendu les contrôles exécutés, les échecs et les vérifications encore à faire. Pour le rendu, la caméra ou le retour de force matériel, contrôler en jeu le comportement touché et signaler les essais qui restent à faire sur le matériel concerné.

## Documentation

- À la fin de chaque modification, mettre systématiquement à jour la documentation concernée : `README.md`, `docs/*.md`, README des projets et dossiers touchés (par exemple `src/RacingGame.Client/vehicles/README.md`, `src/RacingGame.Physics/README.md`, `src/RacingGame.Physics.Headless/README.md`), `controls.md` et `SPECIFICATIONS.md` des véhicules. Elle doit décrire le comportement, les nouveaux paramètres de configuration (rôle, unité, valeur par défaut) et les scénarios ou scripts de vérification ajoutés.
- Modifier la documentation par sections ciblées, sans réécrire les fichiers entiers. Indiquer dans le compte rendu les documents mis à jour, ou préciser qu’aucune documentation n’était concernée.

## Outils réutilisables

- Les scripts de développement sont dans `tools/`, indexés par `tools/README.md`. Avant d’écrire un script ponctuel, vérifier s’il en existe un : importeur de circuits et spéciales Assetto Corsa (`tools/assetto_corsa/`), toolkit GLB. Un script réutilisable se range dans `tools/` et s’ajoute à l’index.
