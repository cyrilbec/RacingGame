# Prompt 08 — Rendu Unreal

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-frontiere.md](contrat-frontiere.md), [contrat-rendu.md](contrat-rendu.md), [contrat-donnees.md](contrat-donnees.md).

- Objectif : `RacingWildlife.h/.cpp` (composants instanciés par espèce, posé/vol, lod ; données par instance), liaison `rg_host_birds` et espèces dans `RacingHostApi`, `tools/unreal/rg_wildlife.py` (import des GLB, matériau avec déplacement de sommets des formules) branché dans `import_content.py` et `prepare.ps1`.
- Axes : adapter au repère local Unreal (+X avant, +Y droite, +Z haut) ; contrôle d'import (envergure selon Y, bec vers +X) qui échoue sinon. Sans GLB (prompt 06 en cours) : import ignoré avec avertissement.
- Liste d'espèces vide : aucun composant créé.
- Fichiers de départ : `Source/RacingGame/RacingHostApi.cpp` (~21-77), `RacingGrass.cpp` (~279-298, instances), `RacingCarPawn.cpp` (~896-944), `tools/unreal/import_content.py` (`import_glb` ~94, `main` ~690), `rg_grass.py` (WPO ~217-251).
- Seul prompt de la vague 1 à utiliser `dotnet` et Unreal dans le worktree du plan.
- Contrôles : `tools/unreal/publish-host.ps1`, `build.ps1`, `test.ps1` ; un test Unreal : aucun composant sans espèce. Unreal absent : le dire.
- Critère de sortie : compilation et tests verts.
