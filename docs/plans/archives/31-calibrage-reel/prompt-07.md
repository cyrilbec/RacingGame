# Prompt 07 — Audit de départ

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-cibles.md](contrat-cibles.md), [contrat-journal.md](contrat-journal.md).

- Objectif et périmètre : mesurer les trois voitures telles qu'elles sont et classer les écarts aux cibles. Aucune modification de code, de manifeste ni de cible. Ce prompt ne lance donc pas de validation.
- Fichiers de départ : `docs/vehicle-calibration.md`, tableau « Outils » (l.12-23) pour les commandes ; `src/RacingGame.Physics.Headless/targets/*.json`. Rien d'autre.
- Mesures, une voiture à la fois (`2024_porsche_992_gt3_r`, `mercedes_amg_gt3`, `porsche_992_gt3_cup`), sorties redirigées vers `artifacts/calibrage-reel/depart/<id>_<essai>.log` et lues par `Select-String` :
  1. `--calibrate <id>` ;
  2. `--limit <id>` ;
  3. `RG_ONLY="calibrage réel : <id>|banc réel : <id>|banc de limite : <id>"` sur le headless ;
  4. `--stage imola_2024 --lap <id>` avec `LAP_QSS_ONLY=1`.
- Ne lire aucun CSV directement. Une commande qui échoue ou une mesure absente : la noter « non mesurée » avec le message, ne pas la contourner.
- Livrables :
  - `docs/plans/31-calibrage-reel/mesures-depart.md` : par voiture, un tableau de toutes les cibles (id, libellé, mesure, bande, confiance, état `OK` / `HORS` / `HORS(est)`, écart en % de la borne la plus proche) ; puis les valeurs du banc sans cible (masse, répartition, SCx, SCz, balance aéro, vitesses de passage des rapports, enveloppe en g tous les 20 km/h).
  - `contrat-journal.md`, section « Écarts de départ » : les dix plus grands écarts de chaque voiture parmi les cibles `sourced` et `derived`, puis les mesures L1-L12 hors bande.
- Scénarios d'itération : aucun ; fin de prompt : pas de validation (aucune modification du code), seulement `python -I tools/check_plans.py`.
- Critère de sortie : les trois tableaux sont complets ou chaque trou est expliqué ; le journal porte au plus trente lignes d'écarts de départ.
- Acquis proposé : `- Prompt 07 : journal.`
