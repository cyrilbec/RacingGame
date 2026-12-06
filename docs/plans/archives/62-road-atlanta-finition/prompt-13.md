# Prompt 13 — Forêt, sous-bois et horizon

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : lisières épaisses, sous-bois et buissons en grappes sous les couverts, pins, forêt lointaine continue sur les collines, sans coupure d'horizon.
- Fichiers de départ : `place_undergrowth.py` (constantes ~43-65 : `UNDER`, `PINE`, `RING` ; mode ville `city` ~315), `content/stages/road_atlanta/vegetation.json`.
- Nouvelle clé `rural` de `dressing/road_atlanta_horizon.json` (fichier nouveau, sans clé `undergrowth`) qui remplace essences, probabilités, distances et plafonds ; sans elle, Sebring donne les mêmes octets (rejoué sur une copie hors dépôt, repères `artifacts/road-uv/sebring/road_frames.json`).
- Essences : `scrub` en sous-bois ; `slash_pine`, `laurel_oak`, `slender_oak` en lisière et en anneau. Anneau à partir de la fin des arbres du mod, altitude suivant le relief ; 2500 arbres lointains et 1200 buissons au plus.
- Code, configuration et tests seulement : ne pas écrire `content/stages/road_atlanta/vegetation.json` (propriétaire : 08). La génération réelle est faite au prompt 12, quand `trackside.json` et `dressing.json` existent.
- Contrôles : tests Python ; essai sur une copie hors dépôt de l'étape : deux passes, mêmes octets, lignes d'origine inchangées.
- Critère de sortie : clés de `rural` et ajouts par essence de l'essai dans « Acquis ».
