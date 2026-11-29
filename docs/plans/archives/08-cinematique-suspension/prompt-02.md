# Prompt 02 — Solveur cinématique pur

Modèle : Sonnet, thinking high (fermeture géométrique, jacobiennes, comparaisons analytiques).

Contrats à lire : [contrat-cinematique.md](contrat-cinematique.md).

- `SuspensionKinematics` : résolution du double triangle et de la biellette pour un débattement et une course de crémaillère donnés, puis tables et dérivées.
- Scénario `SuspensionKinematicsScenarios` : bras parallèles et égaux = carrossage constant ; chasse, inclinaison de pivot et déport statiques retrouvés à partir des points ; Ackermann issu de la biellette ; braquage induit nul pour une biellette alignée sur l'axe instantané ; centre de roulis par la construction géométrique classique (comparaison analytique) ; continuité des tables ; zéro allocation en lecture.
