# Prompt 01 — Inventaire des plots et panneaux des 4 circuits

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-generateur.md](contrat-generateur.md).

- Objectif : mesure seule, aucun code ni contenu modifié. Compter, par circuit, les candidats que la classification du contrat retiendrait, avant de l'implémenter.
- Fichiers de départ : `tools/content/trackside/pilot_inventory.py` (`family()` ~34-42, `mesh_candidates()` ~58-94), `build_physics_pilot.py` (`main()` ~263-307, option `--inventory`). Circuits : `content/stages/{sebring,daytona,long_beach,road_atlanta}` (GLB nommé par `stage.json` « visual »).
- Méthode : lancer l'inventaire existant sur chaque circuit avec sortie dans `artifacts/plan-113/inventaire-<id>.json` (pas de commit de ces fichiers). Avec un script jetable dans `artifacts/plan-113/` (non commité), appliquer à l'inventaire les règles lexicales et de taille du contrat et compter par classe (plot, panneau de freinage, panneau libre) : retenus, rejetés par taille. Ajouter les `brake_board` de `dressing.json`.
- Scénarios d'itération : aucun.
- Critère de sortie : compte rendu avec un tableau circuit × classe (retenus / rejetés) et, par classe, les noms de nœuds ou de matériaux les plus fréquents (5 au plus). Lignes « Acquis » proposées : les comptes par circuit. Commit : aucun fichier à commiter, le prompt est `Fait` sans commit.
