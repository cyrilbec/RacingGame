# Contrat — rangement du dépôt

Lu par les prompts 01, 23, 24, 25, 26, 27. Chaque déplacement est un commit de `git mv` pur, suivi d'un commit de corrections de chemins : l'historique et la détection des renommages restent lisibles.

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

## Contenu (prompt 23)

- `git mv src/RacingGame.Client/{vehicles,stages,surfaces} content/`.
- Jonctions (Windows, `New-Item -ItemType Junction`) `vehicles`, `stages`, `surfaces` dans le projet Godot vers `content/…` : créées par `tools/content/link-content.ps1` (idempotent ; refuse un vrai dossier à la place d'une jonction), appelé par `sync-assets.ps1` (y compris le hook `post-checkout` des worktrees) et par `verify.ps1` avant les tâches Godot. Les jonctions sont ignorées par git (`.gitignore` du projet Godot). Les chemins `res://vehicles/…` et `res://stages/…` ne changent pas ; les `.import` de Godot sont écrits dans `content/` à travers la jonction (versionnés comme aujourd'hui).
- Chemins à corriger (relevé du 2026-12-03 : 115 occurrences dans 52 fichiers) : `Physics.Headless.csproj` (~19, ~21), `HeadlessOptions.cs` (~165), `Program.cs` (~52), scénarios qui remontent jusqu'à `src/RacingGame.Client` (`FrontendContent`, `GameHost`, `Frontend`… ~39/~182/~210, `NativeHostScenarios` ×3), `ArchitectureScenarios`, `FrontiereScenarios` (pour le contenu seulement), `sync-assets.ps1` (~19-20, expression des textures de spéciale), `tools/unreal/import_content.py` (~13), `tools/assetto_corsa/import-ac-track.ps1` (~42-43, ~179), `import_ac_track.py` (~40), `bake-road-uv.ps1` (~25, ~54, ~99), `validate_vehicle_schema.py`, `surfaces/calibrate_offtrack.py` (~22), `native/run-bench.ps1` (~8, ~18), `rg-only-map.txt` (~27), `rg-only-from-diff.ps1` (~39), `.gitignore` (~414-431), Unreal `DefaultGame.ini` et `RacingHostSettings.h` (`ContentRoot`), `RgHostOptions`, défauts de contenu d'`EngineLaunch` (launcher), `HostPaths.ResolveContentRoot` (développement : `<racine>/content`).
- Commande de validation des données : `--vehicles content/vehicles`.

## Clients (prompt 24)

- `git mv src/RacingGame.Client src/clients/RacingGame.Client.Godot` ; `RacingGame.Client.csproj` → `RacingGame.Client.Godot.csproj`, `RacingGame.Client.sln` → `RacingGame.Client.Godot.sln` ; `project.godot` `assembly_name` (~23) ; espaces de noms `RacingGame.Client` → `RacingGame.Client.Godot` dans les `.cs` ; les `.tscn` citent des chemins `res://` (inchangés).
- `git mv src/RacingGame.Unreal src/clients/RacingGame.Client.Unreal` ; `.uproject`, `Source/RacingGame*`, cibles et module inchangés.
- Chemins à corriger : `RacingGame.sln` (~8), `ProjectReference` relatives des deux clients et du launcher, `ArchitectureScenarios` (`Graph` ~28, `Godot.NET.Sdk` ~79-80, ~161-166, ~185, ~199, ~243 : nom `RacingGame.Client.Godot`), `FrontiereScenarios` (~58, ~78), scénarios de remontée de dossier, `verify.ps1` (`--path`), `tools/unreal/*.ps1`, `tools/native/*.ps1`, `rg-only-map.txt`, défauts d'`EngineLaunch` (contrat-session.md), `.gitignore`, `.claude/settings.json` (chemins bloqués éventuels).

## Outils (prompt 25)

- `git mv` des fichiers vers `tools/godot/` et `tools/content/` (liste ci-dessus) ; chemins internes corrigés (`$PSScriptRoot`, `Join-Path`, `res://` inchangés).
- `verify.ps1` : `Join-Path $PSScriptRoot 'godot' $Script` ; nouveau paramètre `-Client godot|unreal|all` (défaut `godot`) transmis par `verify-quick.ps1` ; `unreal` : `tools/native/publish-host.ps1`, `tools/unreal/build.ps1`, `tools/unreal/test.ps1` ; Unreal introuvable → validation partielle signalée, code de retour 0 avec avertissement. `-HeadlessOnly` inchangé.
- `rg-only-map.txt`, `rg-only-from-diff.ps1`, `check_docs_exceptions.txt`, `tools/README.md` mis à jour.

## Export Godot (prompt 26)

- `export_presets.cfg` (`include_filter` ~12) : retirer les données (`vehicles/*/vehicle.json`, `vehicles/*/audio/*`, `stages/*.json`, `stages/*.bin`) ; garder le visuel.
- `tools/godot/export-godot.ps1` : `--export-release "Windows Desktop" <sortie>` (console Godot par défaut), copie de `content/` (données seulement : `*.json`, `*.bin`, `vehicles/*/audio/*`) dans `<sortie>/content/` ; code non nul si un fichier attendu manque ; modèles d'export absents → message avec la commande d'installation.
