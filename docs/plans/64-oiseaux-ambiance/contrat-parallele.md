# Contrat — travail en parallèle

Worktree du plan : `../RacingGame-oiseaux-ambiance` (branche `feature/oiseaux-ambiance`, déjà créée et ancêtre de `main` : `git merge main` la met à jour).

## Où travaille chaque prompt

| Prompts | Lieu | Branche |
|---|---|---|
| 02 puis 03 | `../RacingGame-oiseaux-comportement` | `feature/oiseaux-comportement` |
| 04 | `../RacingGame-oiseaux-session` | `feature/oiseaux-session` |
| 07 | `../RacingGame-oiseaux-godot` | `feature/oiseaux-godot` |
| 09 | `../RacingGame-oiseaux-option` | `feature/oiseaux-option` |
| 05, 06, 08, 14 à 18 et tous les autres | worktree du plan | `feature/oiseaux-ambiance` |

Sous-worktree absent : le créer, `git worktree add <chemin> -b <branche> feature/oiseaux-ambiance` (branche existante d'un essai antérieur : s'arrêter et le signaler). Présent : le reprendre. Tout le travail s'y fait. Il est fusionné et retiré par le prompt 10, jamais par son auteur.

## Fichiers propres (un seul écrivain en vague 1)

| Fichiers | Prompt |
|---|---|
| `Physics.Headless/BirdScenarios.cs` et ses lignes `Run` | 02 |
| `Host/Wildlife/BirdWorld*.cs` | 03 |
| `Session/WildlifeTraffic.cs`, `Session/PhysicsSession*.cs`, `Physics.Headless/WildlifeTrafficScenarios.cs` et ses lignes `Run` | 04 |
| `tools/content/wildlife/*.py`, `recipes/`, `content/stages/sebring/wildlife.json` | 05 |
| `tools/content/wildlife/blender/`, `content/wildlife/<espèce>/` | 06 |
| `Client.Godot/Wildlife/`, `RacingGameRoot.cs`, `Track/StageVisualLoader.cs`, `tools/godot/verify_wildlife.gd` | 07 |
| `Client.Unreal/`, `tools/unreal/` | 08 |
| `Host/Options/OptionCatalog.Wildlife.cs`, `Host/Options/OptionCatalog.cs`, `Host/HostSettings*.cs`, `Host/Session/SessionRequest.cs`, `Host.Contract.Launcher/HostSettingsViews.cs` | 09 |

Contrat, en-têtes, description de scène, `Frontend/Wildlife/`, `link-content.ps1` et tables de la frontière : prompt 01 seul ; en vague 1, personne d'autre n'y touche. Autre fichier à changer : retouche minimale et le dire dans le compte rendu. README et docs : prompt 20.

## Ressources

Dans le worktree du plan, un seul `dotnet` ou Unreal à la fois : réservé au prompt 08 pendant la vague 1 (05 : Python ; 06 : Blender). Chaque sous-worktree a ses `bin/obj`.

## Commit

`git add <chemins>` puis `git commit -m <message> -- <chemins>` ; `index.lock` : réessayer. Jamais `git add -A`, `stash`, `checkout` ni `reset`. Un changement d'autrui dans `git status` n'est pas à traiter.
