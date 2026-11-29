# Prompt 08 — Coalescence

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-api.md](contrat-api.md), [contrat-coalescence.md](contrat-coalescence.md).

- Objectif : fusion des gouttes qui se touchent (volume conservé, moyennes pondérées, plafond du rayon), grille de hachage sans allocation, passes répétées ; la grosse goutte dépasse son seuil et glisse.
- Fichiers de départ : `WindscreenDrops.cs` (méthode privée vide de coalescence, compactage existant) ; code nouveau dans `WindscreenDrops.Coalescence.cs` (classe partielle) ; `head`/`next` alloués au constructeur ; excédent du plafond par `Film.AddVolume`.
- Point délicat : le budget CPU (≤ 1,5 ms par appel à 4 096 gouttes) ; une goutte ne cherche que dans ses 3 × 3 cellules ; aucune racine cubique hors fusion.
- Ne pas modifier `WindscreenDropScenarios.cs` ni `WindscreenScenarios.cs`, ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=pare-brise simulé` ; fin de prompt : headless complet.
- Critère de sortie : les six scénarios `pare-brise simulé` du prompt 02 verts. Essai en jeu à lister : petites gouttes qui grossissent par fusion puis partent en filets.
