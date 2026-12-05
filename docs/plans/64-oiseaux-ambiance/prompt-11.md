# Prompt 11 — Preuves Godot et coût

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-rendu.md](contrat-rendu.md), [contrat-frontiere.md](contrat-frontiere.md).

- Préparer le worktree (`tools/content/link-content.ps1`, import Godot des modèles).
- Preuves automatiques à Sebring (`verify_wildlife.gd` étendu) : modèles des 4 espèces chargés, instances présentes sur un tour, `None` : aucun nœud ni ressource `wildlife` chargée.
- Mesures, `Normal` contre `None`, même trajet : temps CPU moyen et p99 de l'image, part de `Tick` (budget : < 0,2 ms moyen), draw calls, primitives. Fenêtre ou plein écran à annoncer. Dépassement : corriger (LOD, ombres, effectifs) et re-mesurer.
- Relever aussi le temps du thread principal de `GrassBlades`, `RoadScatter` et `WindscreenRain` (chronométrage temporaire, retiré avant commit) : chiffres seuls, aucun déplacement.
- Fichiers de départ : `tools/godot/perf-ablation.ps1`, `Client.Godot/Wildlife/`.
- Aucune planche ni image ouverte.
- Critère de sortie : preuves vertes, chiffres dans « Acquis ».
