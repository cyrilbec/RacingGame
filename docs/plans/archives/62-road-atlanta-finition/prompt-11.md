# Prompt 11 — Public, camping et paddock

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : buttes peuplées (sièges `hill_seats`), camping en grappes près de `RATL_RVs` et `EZuptents`, paddock vivant, postes de commissaires avec personnages (ceux du mod sont exclus), écrans, drapeaux.
- `dressing/road_atlanta.json` sur le modèle de Sebring (`camps`, `corners`, bandes) et de Long Beach (`rows`, `personMinAxisMeters` 30, `blockedGround` avec les noms de ce mod). Personnages seulement au-delà de 30 m, commissaires compris.
- Panneaux de freinage : seulement si l'inventaire et les images de `RATL_SIGNAGE*` n'en montrent pas (le dire).
- Zones tirées de l'inventaire et des repères de virages ; aucun objet sur sol en dur, sous un toit ou devant le premier obstacle.
- Drapeaux du mod (`ballon_string_flags` et autres nœuds de drapeaux) : clé `flagNodes` en fragment `materials_look`.
- Fichiers de départ : `place_dressing.py`, `test_place_dressing.py`, les deux modèles. Code changé : Sebring et Long Beach gardent les mêmes octets.
- Contrôles : tests Python ; deux passes : mêmes octets. `verify_trackside.gd` : prompt 12.
- Critère de sortie : instances par zone et total de personnages dans « Acquis ».
