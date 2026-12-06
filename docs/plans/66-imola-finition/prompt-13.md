# Prompt 13 — Lisières, sous-bois et horizon

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : lisières épaisses, sous-bois et buissons en grappes, arbres lointains continus autour du circuit et du paddock, sans coupure d'horizon ; le modèle n'ayant probablement pas de végétation, c'est la source principale des arbres d'Imola.
- Fichiers de départ : `place_undergrowth.py` (constantes `UNDER`, `PINE`, `RING` ; clé `rural`), `dressing/daytona_horizon.json` et `dressing/road_atlanta_horizon.json` (modèles).
- Créer `dressing/imola_2024_horizon.json` (clé `rural`, sans clé `undergrowth`) : `plane_tree` (parc, bords de piste), `lombardy_poplar` (alignements, anneau lointain), `italian_cypress` (talus, enceintes, paddock), `slender_oak` et `scrub` en sous-bois (identifiants des prompts 16 à 18, vérifiés au prompt 12) ; probabilités, distances et plafonds. Sans ce fichier, les autres circuits donnent les mêmes octets.
- Anneau à partir du bord du terrain, altitude suivant le relief (`terrain.bin`, `far_height.bin` lus, jamais écrits) ; 2500 arbres lointains et 1200 buissons au plus ; rien sur l'asphalte, les stands ni dans les zones de `blockedGround`.
- Code, configuration et tests seulement : ne pas écrire `content/stages/imola_2024/vegetation.json` (propriétaire : 08 ; généré au prompt 12).
- Contrôles : tests Python ; essai sur une copie hors dépôt de l'étape : deux passes, mêmes octets, lignes d'origine inchangées.
- Critère de sortie : clés de `rural` et ajouts par essence de l'essai dans « Acquis ».
