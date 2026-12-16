# Contribuer

## Conventions

- Documentation et messages utilisateur en français. Identifiants et commentaires de code existants en anglais : suivre le fichier modifié.
- Modifications ciblées ; ne pas réécrire un fichier entier. Conserver les fins de ligne du fichier.
- Git ne suit ni modèles (`.glb`), ni banques FMOD (`.bank`), ni ciel (`.hdr`), ni DLL FMOD : ils sont rangés, avec `Godot_exe/`, dans `<dépôt>-ressources`, à côté du dépôt principal (à sauvegarder à part), et copiés à leur place (copies simples, jamais de liens) par `./tools/content/sync-assets.ps1` ; après un export ou une banque reconstruite, `-Collect` (depuis le dépôt principal seulement). Les hooks git qu'il installe (`post-checkout`, `post-merge`, `post-rewrite`) le rejouent à chaque création de worktree, changement de branche, fusion ou rebase ; `-AllWorktrees -Check` contrôle tous les arbres sans rien modifier. Pas de Git LFS. Les sorties de diagnostic vont dans `artifacts/<nom-de-tâche>/` (ignoré par Git).
- Architecture : [ARCHITECTURE.md](ARCHITECTURE.md). Physique : [PHYSICS.md](PHYSICS.md).

## Valider un changement

Le processus complet est dans [`AGENTS.md`](../AGENTS.md) (section « Validation ») et [regles-agents.md](regles-agents.md). En résumé :

1. Préciser le résultat attendu et les comportements existants touchés.
2. Pour un correctif, écrire un scénario headless qui échoue avant et réussit après.
3. Itérer avec les contrôles ciblés : `./tools/test.ps1 -Palier <palier> -Only <fragment>` (paliers `unit`, `architecture`, `reference`, `e2e`).
4. En fin de tâche, `./tools/verify-quick.ps1` depuis la racine (Godot pris dans `Godot_exe/`, sinon `-GodotPath` ou `RACINGGAME_GODOT`) ; `-ImportAssets` si des ressources sont à importer, `-Client unreal|all` pour les contrôles Unreal.
5. Contrôler en jeu le rendu, la caméra et le retour de force matériel, et signaler ce qui reste à tester.
6. Mettre la documentation à jour dans le même changement ; `python -I tools/check_docs.py` doit passer.

## Ajouter un véhicule

1. Créer `content/vehicles/<id>/` avec `vehicle.json`, la scène `model.tscn` (racine `Node3D`, enfant `Asset`, quatre pivots de roue) et le GLB.
2. Suivre le [guide des véhicules](../content/vehicles/README.md) (import, normalisation, manifeste, fiche `SPECIFICATIONS.md`, validation) ; valider le manifeste avec `tools/content/validate_vehicle_schema.py`.
3. Ajouter le véhicule aux tableaux de documentation ([README](../README.md#choisir-ou-créer-un-véhicule), guide des véhicules, [tire-model.md](tire-model.md), README audio), compléter les tables `EXPECTED*` des scripts `tests/godot/verify_*.gd` et vérifier que le headless le charge.

## Ajouter une spéciale

1. Créer `content/stages/<id>/` avec `stage.json`, `route.json`, `terrain.bin`, la scène visuelle et, si besoin, `obstacles.json`. Un dossier sans `stage.json` est ignoré avec un avertissement.
2. Suivre le [guide des spéciales](../content/stages/README.md) (préparation Blender, export, vérification du package, format physique v1).
3. Valider avec `--stages <dossier> --stage <id>` dans le headless.

## Ajouter un scénario headless

1. Ajouter une méthode dans le fichier `*Scenarios.cs` du domaine concerné (`tests/RacingGame.<Assemblage>.Tests/` ou `src/RacingGame.Harness/`), en réutilisant `PhysicsSession`, un pas fixe et des commandes reproductibles.
2. L’enregistrer avec un appel `Run` portant un libellé `PASS` / `FAIL` explicite.
3. Écrire le test (`[Fact(DisplayName = …)]`) dans le projet xUnit ; voir le [guide des tests](../tests/README.md).
4. Utiliser `PhysicsSession.ReferenceStepDeltaSeconds` seulement si le scénario est volontairement à 400 Hz ; sinon passer par `Rate`.
