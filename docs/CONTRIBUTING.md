# Contribuer

## Conventions

- Documentation et messages utilisateur en français. Identifiants et commentaires de code existants en anglais : suivre le fichier modifié.
- Modifications ciblées ; ne pas réécrire un fichier entier. Conserver les fins de ligne du fichier.
- Git ne suit ni modèles (`.glb`), ni banques FMOD (`.bank`), ni ciel (`.hdr`), ni DLL FMOD : ils sont rangés, avec `Godot_exe/`, dans `<dépôt>-ressources`, à côté du dépôt principal (à sauvegarder à part), et reliés à leur place par `./tools/sync-assets.ps1` ; après un export ou une banque reconstruite, `-Collect`. Un nouveau worktree reçoit des copies par le hook git que le script installe. Pas de Git LFS. Les sorties de diagnostic vont dans `artifacts/<nom-de-tâche>/` (ignoré par Git).
- Architecture : [ARCHITECTURE.md](ARCHITECTURE.md). Physique : [PHYSICS.md](PHYSICS.md).

## Valider un changement

Le processus complet est dans [`AGENTS.md`](../AGENTS.md). En résumé :

1. Préciser le résultat attendu et les comportements existants touchés ; lancer la validation sur l’état de départ.
2. Pour un correctif, écrire un scénario qui échoue avant et réussit après.
3. Itérer avec `./tools/verify.ps1 -HeadlessOnly`.
4. En fin de tâche, lancer `./tools/verify.ps1 -GodotPath '<Godot_mono_win64_console.exe>'` (ou définir `RACINGGAME_GODOT`). Ajouter `-ImportAssets` si des ressources sont à importer.
5. Contrôler en jeu le rendu, la caméra et le retour de force matériel, et signaler ce qui reste à tester.

## Ajouter un véhicule

1. Créer `src/RacingGame.Client/vehicles/<id>/` avec `vehicle.json`, la scène `model.tscn` (racine `Node3D`, enfant `Asset`, quatre pivots de roue) et le GLB.
2. Suivre le [guide des véhicules](../src/RacingGame.Client/vehicles/README.md) (import, normalisation, manifeste, fiche `SPECIFICATIONS.md`, validation).
3. Ajouter le véhicule aux tableaux de documentation (guide des véhicules, [tire-model.md](tire-model.md), README audio) et vérifier que le headless le charge.

## Ajouter une spéciale

1. Créer `src/RacingGame.Client/stages/<id>/` avec `stage.json`, `route.json`, `terrain.bin`, la scène visuelle et, si besoin, `obstacles.json`. Un dossier sans `stage.json` est ignoré avec un avertissement.
2. Suivre le [guide des spéciales](../src/RacingGame.Client/stages/README.md) (préparation Blender, export, vérification du package, format physique v1).
3. Valider avec `--stages <dossier> --stage <id>` dans le headless.

## Ajouter un scénario headless

1. Ajouter une méthode dans le fichier `*Scenarios.cs` du domaine concerné (`src/RacingGame.Physics.Headless/`), en réutilisant `PhysicsSession`, un pas fixe et des commandes reproductibles.
2. L’enregistrer avec un appel `Run` portant un libellé `PASS` / `FAIL` explicite.
3. Inscrire le libellé dans le [catalogue des contrôles](../src/RacingGame.Physics.Headless/README.md).
4. Utiliser `PhysicsSession.ReferenceStepDeltaSeconds` seulement si le scénario est volontairement à 400 Hz ; sinon passer par `Rate`.
