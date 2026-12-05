# Prompt 17 — Véhicules du paddock

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-budget.md](contrat-budget.md), [contrat-materiaux.md](contrat-materiaux.md).

- Objectif : les véhicules (`CARS_1`, `PICKUPTRUCK_1`, `RV_VANS_1`, `TRAILER_VAN1`, `TRUCK_TRAILERBACK_1`, `WHEELS_1`, `GOLFKART_1`) cessent d'être des blocs sombres.
- D'abord la cause, mesurée : albédo moyen des textures, `COLOR_0`, métal et rugosité du GLB, alpha mélangé, normales inversées, ombre reçue. Pistes : pas de clé `opaque` pour Sebring ; l'import AC (`tools/content/assetto_corsa/import_ac_track.py`).
- Correction par clés du circuit (`opaque`, famille `vehicule` : peinture réfléchissante, vitres) ; ne remplacer un modèle que s'il reste mauvais après cela, et le signaler comme suite plutôt que le refaire ici.
- Coût : portée de visibilité par maillage si le budget le demande.
- Contrôles : `verify_stage_materials.gd` ; vues `paddock`, `tour*`.
- Critère de sortie : cause écrite en deux lignes, planche `sf-p17`, `gpu_ms` dans « Acquis ».
