# Prompt 20 — Public et commissaires

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-budget.md](contrat-budget.md), [contrat-bord.md](contrat-bord.md).

- Objectif : spectateurs dans les tribunes et au camping, commissaires aux postes, objets `person_*`.
- Source : modèles CC0 (exports MakeHuman/MPFB ou bibliothèques CC0, `SOURCES.md`) ; poses debout, assises, bras levés ; au loin, imposteurs.
- Porte qualité : d'abord une planche de 8 personnages à 5, 20 et 60 m. S'ils ne sont pas crédibles à 20 m : ne placer que la foule lointaine (au-delà de 40 m de l'axe) et le dire.
- Remplacer l'équipage figé d'origine (`crew`) seulement si le résultat est meilleur.
- Spectateurs aux points `balconies` et `terrace` de `tools/content/trackside/buildings/hotel_t7.points.json` (si l'hôtel a été posé).
- Placement par `dressing/sebring.json` ; MultiMesh, aucune animation squelettique ; léger balancement par shader.
- Contrôles : `verify_trackside.gd` ; vues `public`, `paddock`.
- Critère de sortie : planche `sf-p20` ; choix de la porte, instances et `gpu_ms` dans « Acquis ».
