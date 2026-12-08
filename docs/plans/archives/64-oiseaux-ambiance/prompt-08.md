# Prompt 08 — Rendu Unreal

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-frontiere.md](contrat-frontiere.md), [contrat-rendu.md](contrat-rendu.md).

- Objectif : `RacingWildlife.h/.cpp` (composants instanciés par espèce, `Mesh`, `Lod` ; données par instance ; ombre du seul groupe `BirdShadowMesh`/`BirdShadowLod`), pointeur `rg_host_birds` dans `FRacingHostApi` (liaison écrite à la main), lecture de `BirdCount` par son chemin entier ; `tools/unreal/rg_wildlife.py` : import des GLB d'après l'objet `birds` de la description (`rg_scene.describe_stage`), matériau avec déplacement de sommets des formules, constantes de `PresentationConstants` et paramètres de `BirdSpeciesInfo` ; branché dans `import_content.py` (après `trackside.import_models` ~776) et donc dans `prepare.ps1`.
- Aucun littéral `content/`, aucun JSON lu hors description, aucune règle de distance (garde-fou G6 `check-boundary.ps1`, « frontière : client Unreal sans règle »).
- Axes : adapter au repère local Unreal (+X avant, +Y droite, +Z haut) ; contrôle d'import (envergure selon Y, bec vers +X) qui échoue sinon. Sans GLB (prompt 06 en cours) : import ignoré avec avertissement.
- Liste d'espèces vide : aucun composant créé.
- Fichiers de départ : `Source/RacingGame/RacingHostApi.h` (~22) et `.cpp` (`Load` ~7-51, version ~83), `RacingHostSubsystem.cpp` (`TickHost` ~217, `GrassChunk` ~357), `RacingGrass.cpp` (`Tick` ~128, `Take` ~308), `RacingCarPawn.cpp` (`Tick` ~1034), `tools/unreal/import_content.py` (`import_glb` ~95, `main` ~753), `rg_trackside_import.py` (modèle d'import depuis la description), `rg_grass.py` (WPO), `check-boundary.ps1`.
- Seul prompt de la vague 1 à utiliser `dotnet` et Unreal dans le worktree du plan.
- Contrôles : `tools/native/publish-host.ps1`, `tools/unreal/build.ps1` (G6 en tête), `test.ps1` ; un test Unreal (`Source/RacingGame/Tests/`) : aucun composant sans espèce. Unreal absent : le dire.
- Critère de sortie : compilation et tests verts.
