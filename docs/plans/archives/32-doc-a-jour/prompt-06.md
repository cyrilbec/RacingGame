# Prompt 06 — Découper les grosses sections

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-redaction.md](contrat-redaction.md).

- **Objectif** : plus aucune section de plus de 1 200 mots dans le dépôt, et le moins possible au-delà de 800. Les longues lignes deviennent des listes.
- **Fichiers visés** :
  - `src/RacingGame.Client/vehicles/README.md` : « Caractéristiques physiques », « Essuie-glaces (`visual.wipers`) », « Préparer la vue intérieure et le volant », et 4 lignes de plus de 250 mots ;
  - `src/RacingGame.Physics/README.md` : « Forces des pneus », « Direction et retour de force » ;
  - `docs/force-feedback.md` : « Porsche 992 GT3 R » ;
  - `src/RacingGame.Client/vehicles/2024_porsche_992_gt3_r/SPECIFICATIONS.md` : « Modèle et réglages RacingGame » ;
  - puis les autres avertissements `section` et `ligne` de `check_docs.py`, par taille décroissante.
- **Méthode** : découper en `###` par sujet (un paramètre, un sous-système, une voiture), sans réécrire les phrases. Un tableau dont les cellules dépassent 150 mots devient une liste de définitions (`- **clé** (unité, défaut) : rôle`).
- **Hors périmètre** : README du banc (fait au prompt 05) et déplacements entre fichiers (prompts 07 et 08).
- **Validation** : `python -I tools/check_docs.py` sort à 0, aucun avertissement `section` au-delà de 1 200 mots, et les décomptes de nombres sont identiques par fichier. Pas de build.
- **Compte rendu** : avertissements `section` et `ligne` avant et après, plus grosse section restante.
- **Critère de sortie** : commit `docs(plan 32): prompt 06 sections découpées`.
