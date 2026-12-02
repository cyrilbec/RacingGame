# Prompt 21 — Finalisation

Modèle : Haiku, thinking low

Contrats à lire : [contrat-journal.md](contrat-journal.md).

- Objectif et périmètre : documentation, validation complète, archivage. Aucune fonctionnalité, aucun recalage. Une correction de code délicate révélée par la validation est confiée à un sous-agent `sonnet` (escalade de `.claude/skills/launch-plan/SKILL.md`).
- Documentation, à partir du journal et des fichiers de cibles, sans recopier de code :
  1. `docs/calibration-references.md` : remplacer les tableaux de bandes par un renvoi à `src/RacingGame.Physics.Headless/targets/*.json` (source unique), garder un tableau de synthèse par voiture (id, mesure, bande, confiance) et la section sur la constante d'eau mise à jour.
  2. `docs/vehicle-calibration.md` : ajouter l'étape « forme du pneu » (banc de limite, `--limit`) entre les étapes 2 et 4 de la procédure, et une section courte « Chantier de réglage » (classes de contrôles, marqueur, cibles en données, confiance).
  3. `docs/tire-model.md` et `docs/PHYSICS.md` : vérifier que chaque ligne de « Changements du solveur » du journal y est décrite ; compléter sinon.
  4. `SPECIFICATIONS.md` des trois voitures : section « Limites connues » à jour (cibles restées `estimate`, écarts expliqués).
  5. `src/RacingGame.Physics.Headless/README.md` : catalogue des contrôles à jour (banc de limite, cibles).
- Validation : `./tools/verify-quick.ps1` complet depuis la racine (Godot compris). Le marqueur de chantier doit être absent ; s'il existe, `Bloqué (échec : marqueur présent)`.
- Archivage : `git mv docs/plans/31-calibrage-reel docs/plans/archives/`, liens corrigés, `python -I tools/check_plans.py`, commit.
- Compte rendu pour l'utilisateur, à tester sur `feature/calibrage-reel` avant toute fusion :
  - les trois voitures à Imola, sec puis pluie, avec les cinq questions de l'essai du prompt 11 pour chacune ;
  - essais matériels du retour de force listés au journal (« Essais en jeu ») ;
  - contrôle visuel : rien n'a changé au rendu ni à la caméra ;
  - tableau final : par voiture, nombre de cibles bloquantes tenues, cibles restées `estimate`, écart du QSS à la référence réelle.
- Ne pas fusionner vers `main` : attendre l'accord explicite de l'utilisateur.
- Scénarios d'itération : aucun ; fin de prompt : validation complète (`AGENTS.md`).
- Critère de sortie : validation complète sans échec ; plan archivé ; `check_plans.py` sans erreur.
