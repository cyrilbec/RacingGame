# Prompt 04 — Écrans amg et generic

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-portage.md](contrat-portage.md).

- Objectif : `RacingDashboardLayouts.cpp` trace les mises en page `amg` et `generic` à partir de `view.dash_screen` (créneaux `DashSlot` du plan 68), comme `gt3` et `lapTimer`. La texture du modèle n'est plus gardée pour ces voitures.
- Fichiers de départ : ligne « Écrans `amg`, `generic` » du contrat (tracé seul : positions, tailles, polices) ; mise en page existante `gt3` dans `RacingDashboardLayouts.cpp` comme modèle ; choix de la mise en page : `rg_vehicle_visual_info` (champ de disposition de l'écran).
- Validation : `./tools/unreal/build.ps1`, `./tools/unreal/test.ps1`, puis `./tools/unreal/import-content.ps1 -Stage imola_2024 -Vehicle mercedes_amg_gt3` si la voiture n'est pas importée.
- Critère de sortie : build et tests verts. Essai en jeu à lister : Mercedes-AMG GT3 en vue intérieure, toutes les pages.
