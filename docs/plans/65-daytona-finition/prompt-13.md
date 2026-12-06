# Prompt 13 — Lisières, sous-bois et horizon

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : lisières épaisses, sous-bois et buissons en grappes, pins et palmiers lointains continus autour du circuit et de l'infield, sans coupure d'horizon.
- Fichiers de départ : `place_undergrowth.py` (constantes `UNDER`, `PINE`, `RING` ; clé `rural` du plan 62), `dressing/road_atlanta_horizon.json` (modèle), `content/stages/daytona/vegetation.json`.
- Créer `dressing/daytona_horizon.json` (clé `rural`, sans clé `undergrowth`) : essences de Floride (`scrub`, `saw_palmetto` en sous-bois ; `slash_pine`, `washingtonia`, `sabal` en lisière et en anneau), probabilités, distances et plafonds. Sans ce fichier, les autres circuits donnent les mêmes octets.
- Anneau à partir de la fin des arbres du mod, altitude suivant le relief ; 2500 arbres lointains et 1200 buissons au plus ; rien sur l'asphalte de l'infield ni dans les zones de `blockedGround`.
- Code, configuration et tests seulement : ne pas écrire `content/stages/daytona/vegetation.json` (propriétaire : 08). La génération réelle est faite au prompt 12, quand `trackside.json` et `dressing.json` existent.
- Contrôles : tests Python ; essai sur une copie hors dépôt de l'étape : deux passes, mêmes octets, lignes d'origine inchangées.
- Critère de sortie : clés de `rural` et ajouts par essence de l'essai dans « Acquis ».
