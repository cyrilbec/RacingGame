# Prompt 11 — Tribunes, public, paddock et bord de piste

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : bord de piste vivant d'après les repères du circuit : tribunes et gradins peuplés (public en `rows`), paddock et stands (tentes, tables, chaises), postes de commissaires avec personnages, écrans, drapeaux, panneaux de freinage aux virages nommés, éclairage. Éléments du modèle (relevé du prompt 01) conservés ; le reste vient de la bibliothèque.
- `dressing/imola_2024.json` sur le modèle de Daytona et de Long Beach (`camps`, `corners`, bandes, `rows`, `personMinAxisMeters` 30, `blockedGround` avec les noms de ce modèle). Personnages seulement au-delà de 30 m, commissaires compris.
- Zones tirées des repères (virages, voie des stands, ligne droite des stands) ; aucun objet sur sol en dur, sous un toit ou devant le premier obstacle. Plafond de personnages à fixer par script (budget de rendu : prompt 14). Pas de marque réelle.
- Drapeaux du modèle éventuels : clé `flagNodes` en fragment `materials_look`.
- Fichiers de départ : `place_dressing.py`, `test_place_dressing.py`, les modèles. Code changé : les autres circuits gardent les mêmes octets.
- Contrôles : tests Python ; deux passes : mêmes octets. `verify_trackside.gd` : prompt 12.
- Critère de sortie : instances par zone et total de personnages dans « Acquis ».
