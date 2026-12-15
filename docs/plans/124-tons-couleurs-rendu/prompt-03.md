# Prompt 03 — Cibles : zones des photos et cibles par circuit

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-mesure.md](contrat-mesure.md).

- Objectif et périmètre : poser les zones par famille sur les photos de référence des quatre circuits (`sebring`, `daytona`, `long_beach`, `road_atlanta`) et en tirer les cibles chiffrées. Aucun moteur lancé ; seul `tools/look/render_reference.json` change. Les photos restent hors dépôt.
- Fichiers de départ : `tools/look/render_reference.json` (listes de photos) ; `tools/look/render_compare.py` (commandes de zones et de cibles) ; dossiers de photos du contrat. Le sous-agent ne cherche rien d'autre.
- Pour chaque photo du dossier d'un circuit : la regarder (outil de lecture d'image), puis déclarer de deux à cinq zones. Une zone tient entière dans une seule famille, côtés d'au moins 0,05 ; asphalte, béton et herbe au soleil, hors ombre portée ; feuillage dans la masse d'une couronne ; ciel bleu dégagé, loin du soleil, des nuages et de la brume d'horizon. Jamais de voiture, de ligne blanche, de vibreur, de personne ni de panneau dans une zone. Une photo sans zone exploitable (nuit, flou de filé, gros plan) n'est pas déclarée.
- Contrôle de pose : `zones --circuit <c> --photo <fichier> --out captures/p124/zones-<fichier>.png`, regarder l'image produite, corriger tout cadre qui déborde.
- Cibles : `python -I tools/look/render_compare.py targets --write`. Une ligne `MANQUE <circuit> <famille>` : `Bloqué (photos manquantes : <circuit> <famille>)`, en citant le dossier où l'utilisateur doit déposer une photo ; ne pas en chercher sur le web.
- Contrôle de la méthode sur la photo `utilisateur_long_beach_01.png`, à 0,03 près : asphalte 0,50 à 0,56 de luminance, ciel 0,625, herbe 0,43, feuillage 0,19 ; et `targets.image` de `long_beach` à 0,01 près : `p2` 0,116, `p50` 0,464, `p98` 0,739. Un écart plus grand vient d'une zone mal posée : la corriger.
- Scénarios d'itération : aucun ; `python -I tools/look/test_render_compare.py` reste vert.
- Critère de sortie : `targets` rend le code 0 pour les quatre circuits ; chaque famille obligatoire a au moins deux zones par circuit, sinon elle est nommée dans le compte rendu ; « Acquis » proposé : nombre de photos et de zones par circuit, circuits sans photo `utilisateur_*` (centiles informatifs), ciels empruntés.
