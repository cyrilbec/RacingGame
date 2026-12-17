# Prompt 08 — Finalisation

Modèle : Haiku, thinking low

Contrats à lire : [contrat-preuves.md](contrat-preuves.md) (critères 6, 7 et 10).

- Objectif : documentation, contrôles ciblés, archivage. Aucune fonctionnalité nouvelle. Deux cas, selon `Conclusion` du prompt 02 (index, « Acquis »).
- Fichiers de départ : `docs/ARCHITECTURE.md` (sections « Règles de threads », « Threads », « Chemins de présentation »), `src/RacingGame.Host/README.md` (section « présentation (Host/Presentation) »), `docs/plans/README.md` (lecture seule : archivage).
- Étapes, cas `go` :
  1. Documentation par sections ciblées (grep des titres), état actuel sans historique ni numéro de plan : `docs/ARCHITECTURE.md` (ligne du tableau « Threads » pour le travailleur de présentation ; une phrase dans « Règles de threads » : modules `Worker`, un seul écrivain `_ahead`, aucune API Godot ; un paragraphe dans « Chemins de présentation » : blocs en retard d'une image, réglage `PresentationThreading` et son état par défaut selon `final.md`) ; `src/RacingGame.Host/README.md` (liste des modules Worker, `Placement`, comment en ajouter un).
  2. Contrôles : `python -I tools/check_docs.py` ; `./tools/test.ps1 -Palier unit,architecture` (7 échecs `ImpactAudioTests` préexistants à ignorer) ; `git grep -n "Skip = \"rouge" tests` vide ; critère 6 (`git diff --name-only <synchro>..HEAD`).
- Étapes, cas `abandon` : aucune modification de code ni de doc d'architecture ; la section « Mesure (prompt 02) » de `contexte.md` et `mesures.md` portent la conclusion ; vérifier seulement `git diff --name-only <synchro>..HEAD` (aucun fichier hors `docs/plans/133-perf-presentation-parallele/`).
- Archivage (les deux cas) : `python -I tools/check_plans.py` sans erreur, puis `git mv docs/plans/133-perf-presentation-parallele docs/plans/archives/`, liens corrigés, commit.
- Compte rendu : cas traité, contrôles et résultats (échecs compris), docs mises à jour. Ne lancer ni `verify.ps1`, ni `verify-quick.ps1`, ni la suite headless complète : le dire.
- Critère de sortie : tous les prompts `Fait` ou `Abandonné`, `check_plans.py` et `check_docs.py` sans erreur, plan archivé.
