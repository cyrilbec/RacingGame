# Prompt 03 — Clients déplacés et renommés

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-rangement.md](contrat-rangement.md).

- Objectif et périmètre : section « Clients » du contrat : deux commits de `git mv` purs (Godot, Unreal), puis un commit de renommage (projet, solution Godot, `assembly_name`, espaces de noms `RacingGame.Client` → `RacingGame.Client.Godot`) et de corrections de chemins (liste du contrat, `AGENTS.md` et `.claude/settings.json` compris). Les fichiers `.uid` et `.import` suivent leur fichier.
  - `ArchitectureScenarios` et `FrontiereScenarios` : nom `RacingGame.Client.Godot`, dossier `src/clients/…` ; aucune règle assouplie.
  - Cache Godot (`.godot/`) reconstruit : `--headless --import` avant la première vérification.
  - Plans actifs de `docs/plans/` qui citent ces chemins : laissés au prompt 06.
- Fichiers de départ : ceux de la liste du contrat ; `src/RacingGame.Client/project.godot` (~23) ; `AGENTS.md`.
- Scénarios d'itération : `RG_ONLY=architecture|frontière` ; fin de prompt : headless complet, `dotnet build RacingGame.sln`, build du client Godot, `verify_imola_stage.gd`, `./tools/unreal/build.ps1` si Unreal est présent.
- Critère de sortie : plus aucune occurrence de `src/RacingGame.Client` ni `src/RacingGame.Unreal` hors `docs/` (prompt 06) et archives ; contrôles verts.
