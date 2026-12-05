# Prompt 01 — Capture Sebring réparée et mesure de référence

Modèle : Sonnet, thinking medium

- Objectif : `./tools/godot/capture-track-render.ps1 -Tag bord-avant -Stage sebring -State sec` produit ses images (code 0). Aujourd'hui : code 1, aucune image, aucune ligne d'erreur (cause inconnue ; la pile `FmodStudioLayer` du journal n'est qu'un avertissement). Trouver la cause avant de corriger : lancer la console Godot avec les mêmes arguments, lire code de sortie, taille du journal, journal d'événements Windows ; vérifier jonction `stages` et GLB du worktree.
- Ajouter à `tools/godot/capture_track_views.json` (sebring) trois vues `lot-vibreur`, `lot-pneus`, `lot-glissiere`, entre les stations 980 et 1220, cadrées sur ces objets (choisies en regardant les images).
- Vues `lot-*` : temps GPU de chacune écrit dans `gpu.txt` (`<stage> <etat> <qualite> gpu_ms=<x> vue=<nom>`), en 3440×1440 (l'annoncer à l'utilisateur dans le compte rendu) ; `-Compare` doit rester valide.
- Fichiers de départ : `tools/godot/capture-track-render.ps1`, `tools/godot/capture_track_render.gd` (vues ~100-135, `gpu_ms` ~209).
- Contrôle : la commande ci-dessus deux fois de suite ; écart de `gpu_ms` entre les deux relevé.
- Critère de sortie : images `bord-avant` présentes (les conserver dans `captures/`), cause écrite en une ligne, `gpu_ms` des trois vues et résolution dans « Acquis ». Cause introuvable : `Bloqué (échec : …)` avec les pistes écartées.
