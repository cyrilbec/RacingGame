# Prompt 03 — HUD Unreal : télémétrie FFB, suspensions, rejeu

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-portage.md](contrat-portage.md).

- Objectif : `ARacingHud` dessine le panneau de télémétrie FFB et son graphe, la vue des suspensions et les libellés du rejeu, à partir des données publiées. Aucun calcul de règle : échelles et seuils lus dans le code Godot cité, mêmes valeurs, en constantes de dessin.
- Fichiers de départ : lignes « Télémétrie FFB », « Vue des suspensions », « Libellés du rejeu » du contrat ; `RacingHostApi.h` et `.cpp` (ajout de `rg_host_copy_ffb_telemetry` : pointeur et `Resolve`).
- Copie des échantillons dans un tableau préalloué du HUD, une fois par image.
- Validation : `./tools/unreal/build.ps1` puis `./tools/unreal/test.ps1`. Unreal absent : `Bloqué (outillage : Unreal)`.
- Critère de sortie : build et tests verts. Essai en jeu à lister : panneau FFB et graphe au volant, vue des suspensions, rejeu.
