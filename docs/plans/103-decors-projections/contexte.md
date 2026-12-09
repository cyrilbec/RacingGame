# Chantier « décors et projections » — contexte

Conception du plan. Jamais lu par un prompt.

## Fiche de cadrage (09/12/2026)

- Symptôme supposé : projections hors piste peu visibles, lointain pauvre.
- Réussi si (à confirmer après le constat) : gravier et terre nettement visibles hors piste et horizon crédible, pour moins de 1 ms de GPU en plus.
- Priorité : réalisme. Clients : Godot et Unreal. Hors périmètre : physique, FFB, lumière et densité des bords de route.

## Faits établis

- Les projections existent : genres `Dust`, `Grain`, `Clod`, `Turf` (`ParticleKind`), masses et plafonds dans `EffectsPublisher`, rendu dans les deux clients. Surfaces meubles : herbe, gravier, sable, terre ; la boue est de l'herbe mouillée.
- `FarHeightField` (Godot) ne sert qu'aux ombres de nuages : ce n'est pas un relief lointain visible. Unreal affiche le maillage du circuit et les silhouettes de `horizon.json`.
- Les spéciales présentes sont des circuits asphaltés (daytona, imola_2024, long_beach, road_atlanta, sebring) : le meuble n'est que hors piste.

## Décisions

- L'utilisateur avait choisi « projections + lointain » sur un état des lieux faux (09/12/2026). L'inconnue décisive est ce qui manque réellement à l'image : le plan s'arrête au constat, puis le choix reprend avec `/write-plan 103`.
- Options à reprendre alors : régler quantité, taille et durée de vie des particules existantes (le moins cher) ; ajouter des projections qui manquent ; enrichir l'horizon ; ne rien faire.

## Pré-mortem

- Captures non représentatives (véhicule à l'arrêt) : les débits mesurés complètent les images, et l'essai en jeu hors piste tranche.
