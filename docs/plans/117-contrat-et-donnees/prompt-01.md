# Prompt 01 — Prérequis et inventaires

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-contenu.md](contrat-contenu.md), [contrat-constantes.md](contrat-constantes.md).

- Préalable : `git merge origin/main` dans le worktree du plan. Si `IHostFeature` est absent de `src/RacingGame.Host` (grep), le plan 118 (hôte modulaire) n'est pas fusionné : `Bloqué (prérequis : plan 118 non fusionné)`, aucun commit.
- Objectif et périmètre : écrire les deux scripts d'inventaire des contrats (`tools/content/inventory_content.py`, `tools/content/list_mirrored_constants.py`), les lancer, rapporter leurs sorties. Aucune modification de code ni de contenu.
- Fichiers de départ : `tools/content/validate_vehicle_schema.py` (style des scripts : `argparse`, `encoding="utf-8"`, chemins relatifs à la racine du dépôt) ; `src/RacingGame.Host.Contract/FrameView.cs` (`OpponentViews.MaxOpponents`) ; `src/RacingGame.Session/PhysicsSession*.cs` (`MaxOpponents`) ; `src/RacingGame.Host.Native/include/rg_host.h` ; `tools/unreal/rg_constants.py` ; `tools/reference_client/rg_binding.py`.
- Scénarios d'itération : aucun (`python -I` des deux scripts).
- Critère de sortie : scripts commités ; Acquis (3 lignes) : types JSON sans version (noms exacts), groupes de constantes en miroir retenus (`miroir = source`), types sans schéma.
