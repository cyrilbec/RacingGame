# Prompt 13 — Finalisation

Modèle : Haiku, thinking low

- Objectif : documentation et archivage, sans nouvelle fonctionnalité ni validation (la validation complète est faite au prompt 12 ; l'utilisateur teste ensuite).
- Documentation (sections ciblées) : `src/RacingGame.Physics/README.md` (eau du pare-brise : modèle lagrangien, film, balai, paramètres `WindscreenDropSpecs` avec rôle, unité, défaut, scénarios `pare-brise simulé`) ; `src/RacingGame.Client/Vehicle/README.md` s'il décrit `WindscreenRain` ; `docs/ARCHITECTURE.md`, ligne « Chemins de présentation », seulement si elle cite l'eau du pare-brise ; `tools/README.md` (`measure_windscreen_gpu.gd` déjà indexé : vérifier).
- `python -I tools/check_plans.py` sans erreur, puis archivage : `git mv docs/plans/21-pluie-simulee docs/plans/archives/`, liens corrigés, commit.
- Compte rendu : indiquer « `verify-quick` complet passé au prompt 12 » et la liste des essais en jeu restants (essais notés aux prompts 05, 06, 07, 08, 10, 11), avec la commande de lancement du jeu.
