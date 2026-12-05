# Prompt 12 — Gomme déposée et traces de freinage

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-budget.md](contrat-budget.md), [contrat-rubans.md](contrat-rubans.md).

- Objectif : chaussée « de course » dès le premier tour, sans toucher à l'adhérence : traces de freinage avant les virages, gomme sur la trajectoire, traces en sortie.
- Générateur déterministe `tools/content/trackside/build_marks.py` : zones de freinage déduites de la courbure de `route.json` (repères de route), rubans `kind: skid` d'opacité et longueur variées (graine 20261205), dans la largeur de piste.
- La gomme simulée (`rubber.bin`, `RubberOverlay`) ne change pas ; les rubans restent plus discrets qu'elle.
- Contrôles : test Python synthétique ; `verify_ribbons.gd` ; `verify_wet_track.gd`.
- Critère de sortie : planche `sf-p12` crédible (ni tapis noir ni traces hors piste) ; nombre de traces dans « Acquis ».
