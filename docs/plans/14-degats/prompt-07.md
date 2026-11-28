# Prompt 07 — Modèle 3D Porsche (Blender)

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-modele-3d.md](contrat-modele-3d.md).

- **Prérequis** : l'utilisateur a ouvert dans Blender le modèle source de la Porsche (GLB du jeu : `src/RacingGame.Client/vehicles/2024_porsche_992_gt3_r/2024_porsche_992_gt3_r.glb`). Demander le chemin du `.blend` ou du `.glb` source et la licence si elles ne sont pas connues. Aucun build ; ce prompt peut tourner en parallèle d'un autre.
- **Outils** : serveur MCP Blender (`get_addon_status`, `get_scene_info`, `execute_blender_code`, `look`). Rechercher les nœuds par type, jamais par nom traduit.
- **Étapes**
  1. **Inventaire** : objets, maillages, matériaux, parties non reliées, nœuds cités par `vehicle.json` (liste extraite par script du manifeste, pas du GLB). Compte rendu à l'utilisateur, avec confirmation, avant toute modification.
  2. **Séparation** de `dmg_splitter` et `dmg_wing` (matériau, parties non reliées ou volume), puis bouchage des ouvertures.
  3. **Formes** `dmg_<zone>` sur la carrosserie extérieure, selon le contrat : déplacement vers l'intérieur, décroissance, bruit à graine fixe. Script conservé dans `tools/blender/` pour pouvoir le relancer sur la Mercedes.
  4. **Contrôle visuel** par `look` à poids 0, 0,5 et 1 par zone, puis export GLB (morph targets inclus) à la place de l'original, original sauvegardé selon le contrat.
- **Vérifications**
  - Comparaison des chemins de nœuds avant et après l'export, par script : aucun chemin cité ne disparaît.
  - Import Godot des ressources (`-ImportAssets`, sans validation complète) : la voiture s'affiche comme avant à poids 0.
- **Doc** : section « Modèle 3D » de `docs/degats.md` (conventions, script, relance) ; `tools/README` si l'outil y est listé.
- **Essais restants** : contrôle en jeu de l'apparence, à lister.
