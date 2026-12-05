# Prompt 08 — Chaussée de ville

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : rues crédibles : plaques d'égout et grilles (`kind: manhole`), rapiéçages (`patch`), passages piétons et marquages usés (`crosswalk`), traces de freinage et gomme (`skid`), grain d'enrobé. Aucun effet physique.
- Générateur déterministe étendant `build_marks.py` ; emplacements dans `tools/content/trackside/dressing/long_beach_road.json` : stations calculées depuis `route.json` (freinages : courbure) et l'inventaire (rues croisées).
- Les marquages et `Groove` d'origine restent ; pas de doublon.
- Contrôles : test Python ; deux passes : mêmes octets.
- Critère de sortie : rubans par type dans « Acquis ».
