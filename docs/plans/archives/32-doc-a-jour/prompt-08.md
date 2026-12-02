# Prompt 08 — Texte commun des fiches véhicules

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-redaction.md](contrat-redaction.md).

- **Objectif** : le texte de méthode recopié entre `src/RacingGame.Client/vehicles/2024_porsche_992_gt3_r/SPECIFICATIONS.md` et `.../mercedes_amg_gt3/SPECIFICATIONS.md` n'existe plus qu'à un seul endroit (144 fenêtres de 14 mots communes au départ).
- **Repérage** : un script Python jetable, dans le scratchpad et hors dépôt, liste les paragraphes qui partagent au moins une fenêtre de 14 mots (texte en minuscules, liens réduits à leur texte, blocs de code ignorés). Faire de même avec `porsche_992_gt3_cup/SPECIFICATIONS.md`, `docs/tire-model.md` (27 fenêtres avec la GT3 R) et `src/RacingGame.Audio/README.md` (22 avec le README des véhicules).
- **Règle** :
  - texte de méthode identique (comment mesurer, d'où vient un paramètre) : il va une fois dans `src/RacingGame.Client/vehicles/README.md`, ou dans `docs/vehicle-calibration.md` s'il s'agit de calibrage ; chaque fiche garde un lien ;
  - texte qui porte des valeurs propres à une voiture : il reste dans la fiche ;
  - doublon entre un doc et une fiche : on garde la source la plus générale et l'autre renvoie par lien.
- **Garde** : aucune valeur ni référence constructeur ne change. Le décompte des nombres de chaque fiche est identique, hors paragraphes de méthode sans valeur propre.
- **Validation** : `python -I tools/check_docs.py` sort à 0, et le script repère moins de 20 fenêtres communes entre les deux fiches. Pas de build.
- **Compte rendu** : fenêtres communes avant et après pour chaque paire, paragraphes déplacés et leur destination.
- **Critère de sortie** : commit `docs(plan 32): prompt 08 fiches véhicules factorisées`.
