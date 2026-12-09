# Prompt 04 — Validation du modèle sur le diagramme g-g-v

Modèle : Sonnet, thinking high (écart entre modèle et solveur à expliquer)

Contrats à lire : [contrat-modele.md](contrat-modele.md).

- Objectif : commande `validate` : enveloppe g-g-v du modèle identifié (états stationnaires : `ayMax` à v, `axMax`, `axMin`) contre `ident.json`, écart ≤ 3 % partout, sur GT3 R et Mercedes.
- Fichiers de départ : `tools/ai/optimal_lap/model.py`, `identify.py` (prompt 03) ; au besoin `src/RacingGame.Physics.Headless/MltpExport.cs` (essais du prompt 02, s'ils mesurent mal : pneus froids, vitesse non stabilisée).
- Si l'écart dépasse 3 % : chercher la cause dans l'ordre (mesure, transfert de charge, sensibilité à la charge, répartition de raideur au roulis, carrossage absent du modèle) ; une correction du modèle reste dans la forme du contrat ou ajoute un paramètre documenté dans le contrat (ajout permis, pas de renommage).
- Essai Python ajouté : `test_validate.py` sur les `ident.json` commités en exemple réduit (`tools/ai/optimal_lap/examples/`, quelques Ko).
- Reprise (après le plan 98) : `validate`, `test_validate.py` et les exemples existent ; relancer `validate` sur les deux couples ; remplacer les exemples de `tools/ai/optimal_lap/examples/` (d'avant le plan 98) par ceux des nouveaux exports (`reduce_example.py`).
- Scénarios d'itération : `pytest tools/ai/optimal_lap`.
- Critère de sortie : tableau des écarts (voiture × vitesse × grandeur) dans « Acquis » en une ligne de maximum ; tous ≤ 3 %.
