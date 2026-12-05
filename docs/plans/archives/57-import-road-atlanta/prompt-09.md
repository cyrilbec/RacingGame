# Prompt 09 — Correctif de recette 1

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-regles.md](contrat-regles.md).

La recette (prompt 06) refuse la liste visuelle : 4 « non ». Rapport : `artifacts/ac-validation/road_atlanta/recette.md`.

- L2 : herbe 0,3 à 2,3 cm sous le vibreur, ses brins le traversent (vue depart, 151 triangles sur 172).
- L4 : rectangles pointillés (alpha-hash) dans le ciel (tour03, 06, 08, depart ; visibles aussi sur Sebring tour05, cause probable dans le client).
- L9 : dalle `RATL_CONC_PITS` hors liste road (stations 3887-3919), sèche sous la pluie (tour12, luminance 200→206 contre 142→118 pour la route).
- L10 : 10 arbres à moins de 30 m de l'axe au pied surélevé de plus de 1 m, max 3,2 m, sur `RATL_OUTGRASS` (stations 1688-1704).

Pour chaque défaut :

1. Reproduire par une mesure ou un contrôle qui échoue (capture ciblée ; ajouter la vue manquante pour L10).
2. Corriger par la recette, les configurations ou le code générique, sans modifier les données d'un circuit livré ; pour L4, isoler d'abord la cause.
3. Montrer que la même mesure passe. Cause non corrigeable sans élargir un seuil ou changer un circuit livré : le dire avec la mesure, sans forcer.

Défaut annexe à corriger si c'est borné : `capture-track-render.ps1` n'isole que `APPDATA` (ignoré par .NET), les captures utilisent le vrai dossier de réglages ; isoler par `RACINGGAME_USERDATA`.

Ne fermer aucun Godot non lancé par soi.

Réussi si : L2, L4, L9 et L10 sans « non » (ou cause démontrée hors portée), V1 à V7 verts.
