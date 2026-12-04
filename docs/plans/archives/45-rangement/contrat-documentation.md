# Contrat — documentation après le rangement

Lu par le prompt 06. Objectif : aucun document ne cite un ancien chemin. Lire chaque document par titres (grep), puis la section utile. `AGENTS.md` est déjà corrigé par les prompts 02 à 04 : le relire sans le réécrire.

## Remplacements

| Ancien | Nouveau |
|---|---|
| `src/RacingGame.Client/vehicles`, `…/stages`, `…/surfaces` | `content/vehicles`, `content/stages`, `content/surfaces` |
| `src/RacingGame.Client` (projet, dossier) | `src/clients/RacingGame.Client.Godot` |
| `RacingGame.Client` (assembly, espace de noms) | `RacingGame.Client.Godot` |
| `src/RacingGame.Unreal` | `src/clients/RacingGame.Client.Unreal` |
| `tools/<script>.gd` et son lanceur `.ps1` | `tools/godot/<script>` |
| outils de données listés dans contrat-rangement.md | `tools/content/<outil>` |
| `./tools/verify-quick.ps1` (Godot seul) | `./tools/verify-quick.ps1 -Client godot\|unreal\|all` (défaut `godot`) |

## Documents

- `docs/ARCHITECTURE.md` : table « Modules » (noms des clients), règle « contenu commun dans `content/`, jamais dans un projet de client (vérifié : architecture : contenu hors de src) », chemins.
- `docs/ARCHITECTURE-GLOBALE.md` : arborescence, « Les données du jeu » (`content/`), « Outils et validation », « Par où commencer ».
- `README.md` (racine) : arborescence, lancement, export Godot (`tools/godot/export-godot.ps1`).
- `docs/portage-moteur.md`, `docs/CONTRIBUTING.md`, `docs/force-feedback.md`, `docs/replay.md`, `docs/import-circuit-assetto-corsa.md`, `docs/integration-circuit-toolkit.md`, `docs/PHYSICS.md`, `docs/aerodynamics.md`, `docs/tire-model.md`, `docs/vehicle-calibration.md`, `docs/degats.md`, `docs/regles-agents.md` : chemins seulement.
- README de modules : `src/RacingGame.Host/README.md`, `src/RacingGame.Launcher/README.md`, `src/RacingGame.Physics.Headless/README.md` et `CATALOGUE.md`, README du client Godot et `src/clients/RacingGame.Client.Unreal/README.md`, `content/*/README.md`, `tools/README.md`, `tools/native/README.md`, `tools/content/assetto_corsa/README.md`, `tools/content/road_uv/README.md`.
- `docs/plans/` : plans actifs seulement (chemins cités dans leurs contrats et prompts) ; jamais les archives.
- Mémoire de l'utilisateur : hors périmètre (pas de fichier du dépôt).

## Contrôles de fin de prompt

- `python -I tools/check_docs.py` sans erreur ; `check_docs_exceptions.txt` sans exception devenue inutile.
- Recherche sans résultat hors `docs/plans/archives/` : `src/RacingGame.Client/`, `src/RacingGame.Unreal/`, `RacingGame.Client.csproj`, `tools/verify_` (hors `tools/godot/`).
