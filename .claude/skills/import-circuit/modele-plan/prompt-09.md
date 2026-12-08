# Prompt 09 — Oiseaux

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-regles.md](contrat-regles.md).

1. Choisir 2 à 4 espèces d'après le voisinage du circuit (tableau « Circuits » de `docs/plans/archives/64-oiseaux-ambiance/contrat-donnees.md` ou du plan 64 s'il est encore actif ; espèces de `content/wildlife/species.json`) : herbe ou aéroport → `white_ibis`, `cattle_egret`, `american_crow` ; urbain ou bord d'eau → `western_gull`, `rock_pigeon` ; forêt ou campagne → `american_crow`, `starling`, `common_buzzard` ; rapaces (`soar`) : une espèce, en zone dégagée seulement.
2. Paramètres, consignés dans la recette et dans `contexte.md` : 12 à 20 groupes et 150 à 300 oiseaux au total (moitié si le circuit est sans herbe ou sans bord dégagé) ; distance à l'axe 8 à 30 m ; pente maximale 20° ; sol permis : matériaux hors chaussée ; perchoirs : arbres de `vegetation.json` à moins de 40 m de l'axe, sinon clôtures de `trackside.json`.
3. Écrire `tools/content/wildlife/recipes/{ID}.json` d'après `tools/content/wildlife/recipes/sebring.json`, puis lancer deux fois `python -I tools/content/wildlife/place_birds.py --stage content/stages/{ID} --recipe tools/content/wildlife/recipes/{ID}.json` : mêmes octets, contrôles de l'outil sans erreur.
4. Aucune zone ne convient (ni sol, ni perchoir) : pas de `wildlife.json`, le dire dans `contexte.md`, ne pas bloquer.
5. Ne jamais modifier les autres circuits. Écrire le résultat (espèces, groupes, oiseaux) dans `Acquis` de l'index.

Réussi si : `content/stages/{ID}/wildlife.json` déterministe, ou absence justifiée dans `contexte.md`.
