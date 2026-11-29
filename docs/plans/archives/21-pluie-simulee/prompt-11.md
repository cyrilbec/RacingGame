# Prompt 11 — Balai : bourrelet, dépôt, film résiduel

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-api.md](contrat-api.md), [contrat-balai.md](contrat-balai.md).

- Objectif : le balai ramasse gouttes et film dans le secteur balayé (sans `atan2` par goutte), forme un bourrelet par classes radiales, le pousse vers l'extrémité par la force centrifuge ω²r, le dépose en fin de course ou à l'arrêt, laisse un film résiduel strié.
- Fichiers de départ : `WindscreenDrops.cs` (méthode privée vide du balai, angles interpolés par sous-pas déjà fournis) ; code nouveau dans `WindscreenDrops.Wiper.cs` (classe partielle) ; `bead`, `dir` alloués au constructeur, remis à zéro par `Reset` ; film par `Film.Cells` ; dépôt par `Add` ou `Film.AddVolume`.
- Points délicats : boîte des cellules par sous-pas (pas de parcours de toute la grille), ordre k = 15 → 0 du transport, dépôt après le balayage du sous-pas du retournement.
- Ne pas modifier `WindscreenDropScenarios.cs` ni `WindscreenScenarios.cs`, ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=pare-brise simulé` ; fin de prompt : headless complet.
- Critère de sortie : les huit scénarios `pare-brise simulé` verts. Essai en jeu à lister : bourrelet poussé, bandes d'eau aux fins de course, stries après passage, vitesse rapide contre intermittent.
