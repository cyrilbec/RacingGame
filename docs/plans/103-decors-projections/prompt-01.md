# Prompt 01 — Constat de l'horizon

Modèle : Sonnet, thinking low

- Objectif : capturer l'horizon des circuits dans les deux clients et noter les défauts visibles.
- Fichiers de départ : `tools/unreal/capture-track-render.ps1` et `tools/godot/capture-track-render.ps1` (bloc `param`). Vues `track`, état `sec`, qualité `Haut`, `-Tag constat103`, pour `sebring` et `road_atlanta`. Une seule instance de moteur à la fois.
- Regarder les images et écrire dans `constats.md`, section « Horizon » : par circuit et par client, 3 lignes (ce qui se voit au loin, défaut le plus gênant), chemin de l'image et coût GPU de `gpu.txt` s'il est produit.
- Client indisponible : le noter et continuer.
- Scénarios d'itération : aucun.
- Critère de sortie : `constats.md` porte la section « Horizon » avec les chemins d'images.
