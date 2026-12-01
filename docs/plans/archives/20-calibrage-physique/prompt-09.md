# Prompt 09 — Bilan et point de décision du modèle d'eau

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-references.md](contrat-references.md), [contrat-calage.md](contrat-calage.md).

- Objectif et périmètre : décider si le calage suffit ou si le modèle d'eau doit changer (option C de `contexte.md`). Seule modification de `src/` permise : la liste `CalibrationTargets.Informative`.
- Commandes : `--calibrate-real <véhicule>` pour les trois voitures, lignes `REF` seules (`Select-String '^REF'`).
- Fichier à écrire : `docs/plans/20-calibrage-physique/mesures-finales.md` : un tableau par voiture (Id, départ d'après `mesures-depart.md`, final, bande, état), puis les bandes encore hors avec le levier essayé (Acquis des prompts 06, 07, 13, 08).
- Décision, dans cet ordre (l'état `HORS` désigne une bande `Blocking`, `HORS(est)` une estimation) :
  1. une bande W `HORS` (W16 comprise) : statut `Bloqué (décision : option C)`, sans autre action. Le compte rendu donne les Id, les valeurs et la phrase « reprendre /write-plan en mise à jour du plan 20 avec mesures-finales.md ». Ne pas relancer ce prompt avec un modèle supérieur : la mesure ne changera pas ;
  2. une bande D, P, M ou C `HORS` : `Bloqué (échec : bande <Id>)` ;
  3. seulement des bandes `HORS(est)` : les ajouter à `CalibrationTargets.Informative` (couples véhicule, Id), les lister dans `mesures-finales.md` sous « Estimations non tenues » (valeur, bande, levier essayé) : une estimation ne bloque pas et ne justifie pas un changement de modèle ; statut `Fait` ;
  4. aucune bande hors : statut `Fait`.
- Scénarios d'itération : `RG_ONLY="calibrage réel"` (cas 3 seulement) ; fin de prompt : headless complet si `src/` a changé, sinon aucune validation.
- Critère de sortie : `mesures-finales.md` complet et statut selon la décision ; cas 3 et 4 : scénarios `calibrage réel` verts ; Acquis : décision, Id hors, bandes rendues informatives.
