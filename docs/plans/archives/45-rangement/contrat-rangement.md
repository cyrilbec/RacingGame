# Contrat — rangement du dépôt

Lu par les prompts 01 à 06. Préalable : plans 25, 43 et 44 fusionnés dans `main`. Chaque déplacement est un commit de `git mv` pur, suivi d'un commit de corrections de chemins : l'historique et la détection des renommages restent lisibles.

## Arborescence cible

```
content/                               données communes : vehicles/, stages/, surfaces/ (ex-src/RacingGame.Client/…)
src/
  RacingGame.Physics … Frontend, Host, Host.Native, Launcher, Physics.Headless   (inchangés)
  clients/RacingGame.Client.Godot/     ex-src/RacingGame.Client (projet, assembly, espaces de noms renommés)
  clients/RacingGame.Client.Unreal/    ex-src/RacingGame.Unreal (dossier seul ; RacingGame.uproject et module C++ RacingGame inchangés)
tools/
  verify.ps1, verify-quick.ps1, check_docs.py, check_plans.py, rg-only-*  (génériques, à la racine de tools/)
  godot/     tous les .gd, leurs lanceurs .ps1, capture_track_views.json
  unreal/    (existant)      native/  (existant)
  content/   assetto_corsa/, blender/, road_uv/, surfaces/, tire_sheets/, sync-assets.ps1, link-content.ps1,
             validate_vehicle_schema.py, tire_sheet.py, glb_geometry.py, generate_chassis_probes.py, analyze_vehicle_aero.py, bake-road-uv.ps1
```

## Jonction (prompt 01)

Essai jetable, jamais commité : dans le worktree, `src/RacingGame.Client/vehicles` déplacé vers `content/vehicles`, jonction (`New-Item -ItemType Junction`) à sa place ; import Godot (`--headless --import`, console de `Godot_exe`) puis `tools/verify_vehicle.gd` sur `porsche_992_gt3_cup` ; tout remis en place (`git status` vide). Vert → « Acquis » : « jonction acceptée ». Rouge → « Acquis » : « jonction refusée : copie par sync-assets.ps1 » ; le prompt 02 copie alors `content/…` vers le projet Godot (copie ignorée par git) au lieu de créer des jonctions.

## Contenu (prompt 02)

- `git mv src/RacingGame.Client/{vehicles,stages,surfaces} content/`.
- Jonctions (Windows, `New-Item -ItemType Junction`) `vehicles`, `stages`, `surfaces` dans le projet Godot vers `content/…` : créées par `tools/content/link-content.ps1` (idempotent ; refuse un vrai dossier à la place d'une jonction), appelé par `sync-assets.ps1` (y compris le hook `post-checkout` des worktrees) et par `verify.ps1` avant les tâches Godot. Les jonctions sont ignorées par git (`.gitignore` du projet Godot). Les chemins `res://vehicles/…` et `res://stages/…` ne changent pas ; les `.import` de Godot sont écrits dans `content/` à travers la jonction (versionnés comme aujourd'hui).
- Chemins à corriger (relevé du 2026-12-03 : 115 occurrences dans 52 fichiers) : `Physics.Headless.csproj` (~19, ~21), `HeadlessOptions.cs` (~165), `Program.cs` (~52), scénarios qui remontent jusqu'à `src/RacingGame.Client` (`FrontendContent`, `GameHost`, `Frontend`… ~39/~182/~210, `NativeHostScenarios` ×3), `ArchitectureScenarios`, `FrontiereScenarios` (pour le contenu seulement), `sync-assets.ps1` (~19-20, expression des textures de spéciale), `tools/unreal/import_content.py` (~13), `tools/assetto_corsa/import-ac-track.ps1` (~42-43, ~179), `import_ac_track.py` (~40), `bake-road-uv.ps1` (~25, ~54, ~99), `validate_vehicle_schema.py`, `surfaces/calibrate_offtrack.py` (~22), `native/run-bench.ps1` (~8, ~18), `rg-only-map.txt` (~27), `rg-only-from-diff.ps1` (~39), `.gitignore` (~414-431), Unreal `DefaultGame.ini` et `RacingHostSettings.h` (`ContentRoot`), `RgHostOptions`, défauts de contenu du launcher (`EngineLaunchSettings.ContentDirectory`), `HostPaths.ResolveContentRoot` (développement : `<racine>/content`, racine trouvée par `EngineLaunch.FindRepositoryRoot`).
- Commande de validation des données : `--vehicles content/vehicles`. `AGENTS.md` est corrigé dans le même commit que les chemins (« Lecture » : `content/` ; « Validation » : `--vehicles content/vehicles`) : les sous-agents des prompts suivants le chargent tel quel.
- Contrôle écrit avant le déplacement, vu rouge puis vert : « architecture : contenu hors de src » (`ArchitectureScenarios`) : aucun `vehicle.json` ni `stage.json` sous `src/`, jonctions non suivies (attribut `ReparsePoint`).

## Clients (prompt 03)

- `git mv src/RacingGame.Client src/clients/RacingGame.Client.Godot` ; `RacingGame.Client.csproj` → `RacingGame.Client.Godot.csproj`, `RacingGame.Client.sln` → `RacingGame.Client.Godot.sln` ; `project.godot` `assembly_name` (~23) ; espaces de noms `RacingGame.Client` → `RacingGame.Client.Godot` dans les `.cs` ; les `.tscn` citent des chemins `res://` (inchangés).
- `git mv src/RacingGame.Unreal src/clients/RacingGame.Client.Unreal` ; `.uproject`, `Source/RacingGame*`, cibles et module inchangés.
- Chemins à corriger : `RacingGame.sln` (~8), `ProjectReference` relatives des deux clients et du launcher, `ArchitectureScenarios` (`Graph` ~28, `Godot.NET.Sdk` ~79-80, ~161-166, ~185, ~199, ~243 : nom `RacingGame.Client.Godot`), `FrontiereScenarios` (~58, ~78), scénarios de remontée de dossier, `verify.ps1` (`--path`), `tools/unreal/*.ps1`, `tools/native/*.ps1`, `rg-only-map.txt`, défauts de lancement du launcher (`EngineLaunchSettings`), `.gitignore`, `.claude/settings.json` (chemins bloqués éventuels), `AGENTS.md` (« Lecture » : `src/clients/` ; tout chemin `src/RacingGame.Client` ou `src/RacingGame.Unreal`), dans le même commit que les chemins.

## Outils (prompt 04)

- `git mv` des fichiers vers `tools/godot/` et `tools/content/` (liste ci-dessus) ; chemins internes corrigés (`$PSScriptRoot`, `Join-Path`, `res://` inchangés).
- `verify.ps1` : `Join-Path $PSScriptRoot 'godot' $Script` ; nouveau paramètre `-Client godot|unreal|all` (défaut `godot`) transmis par `verify-quick.ps1` ; `unreal` : `tools/native/publish-host.ps1`, `tools/unreal/build.ps1`, `tools/unreal/test.ps1` ; Unreal introuvable → validation partielle signalée, code de retour 0 avec avertissement. `-HeadlessOnly` inchangé.
- `rg-only-map.txt`, `rg-only-from-diff.ps1`, `check_docs_exceptions.txt`, `tools/README.md` mis à jour ; `AGENTS.md` : chemins d'outils (`tools/godot/`) et `verify-quick -Client`, dans le même commit.

## Export Godot (prompt 05)

- `export_presets.cfg` (`include_filter` ~12) : retirer les données (`vehicles/*/vehicle.json`, `vehicles/*/audio/*`, `stages/*.json`, `stages/*.bin`) ; garder le visuel.
- `tools/godot/export-godot.ps1` : `--export-release "Windows Desktop" <sortie>` (console Godot par défaut), copie de `content/` (données seulement : `*.json`, `*.bin`, `vehicles/*/audio/*`) dans `<sortie>/content/` ; code non nul si un fichier attendu manque ; modèles d'export absents → message avec la commande d'installation. Le jeu exporté lit `content/` à côté de l'exécutable (`HostPaths.ResolveContentRoot`) ; le profil Godot du launcher peut pointer sur l'exécutable exporté (`Arguments` sans `--path`).
