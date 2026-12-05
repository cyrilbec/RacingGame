# Prompt 08 — Chaussée de ville

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-budget.md](contrat-budget.md), [contrat-outils.md](contrat-outils.md).

- Objectif : rues crédibles : plaques d'égout et grilles (`kind: manhole`), rapiéçages (`patch`), passages piétons et marquages usés (`crosswalk`), traces de freinage et gomme (`skid`), grain d'enrobé. Aucun effet physique.
- Générateur déterministe étendant `build_marks.py` ; emplacements dans `tools/content/trackside/dressing/long_beach_road.json` (stations relevées sur images).
- Les marquages et `Groove` d'origine restent ; pas de doublon visible.
- Contrôles : test Python ; `verify_ribbons.gd` ; `verify_wet_track.gd` ; vues `tour*` sec et mouillé.
- Critère de sortie : planche `lb-p08` ; rubans par type et `gpu_ms` dans « Acquis ».
