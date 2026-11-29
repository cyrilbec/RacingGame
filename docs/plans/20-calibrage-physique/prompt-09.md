# Prompt 09 — Bilan et point de décision du modèle d'eau

Modèle : Haiku, thinking low

Contrats à lire : [contrat-references.md](contrat-references.md), [contrat-calage.md](contrat-calage.md).

- Objectif et périmètre : décider si le calage suffit ou si le modèle d'eau doit changer (option C de `contexte.md`). Aucune modification de `src/`.
- Commandes : `--calibrate-real` pour les deux voitures, lignes `REF` seules (`Select-String '^REF'`).
- Fichier à écrire : `docs/plans/20-calibrage-physique/mesures-finales.md` : un tableau par voiture (Id, départ d'après `mesures-depart.md`, final, bande, OK/HORS), puis les bandes encore `HORS` avec le levier essayé (Acquis du prompt 08).
- Décision :
  - aucune bande `HORS` : statut `Fait` ;
  - au moins une bande W `HORS` : statut `Bloqué (décision : option C)`, sans autre action. Le compte rendu donne les Id, les valeurs et la phrase « reprendre /write-plan en mise à jour du plan 20 avec mesures-finales.md ». Ne pas relancer ce prompt avec un modèle supérieur : la mesure ne changera pas ;
  - bande D, P ou M `HORS` : `Bloqué (échec : bande <Id>)`.
- Scénarios d'itération : aucun ; pas de validation (aucune modification de code).
- Critère de sortie : `mesures-finales.md` complet et statut selon la décision ; Acquis : décision et Id hors.
