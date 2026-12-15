# Prompt 10 — Finalisation

Modèle : Haiku, thinking low

- Objectif : documentation générale, contrôles ciblés de l'ensemble du chantier, puis archivage. Aucune nouvelle fonctionnalité.
- Documentation :
  - `docs/force-feedback.md`, « Courbe de référence Mz(α) » : Mz issu de la brosse discrétisée, et plus de `decayExponent` ;
  - `docs/tire-model.md` : vérifier la cohérence des sections ajoutées aux prompts 05 et 06, et retirer toute mention de `pressureSensitivity`, `pneumaticTrail` ou `TrailShape` ;
  - `src/RacingGame.Physics.Headless/README.md` : ajouter les scénarios « brosse discrétisée : … » et « pression : … » ;
  - `docs/calibration-references.md` : les coefficients de pression y sont notés « estimation ».
- Contrôles : `RG_ONLY=brosse discrétisée|pression :|texture FFB|alignement Mz|Empreinte|architecture`, puis `python -I tools/check_docs.py` et `python -I tools/check_plans.py`. Une correction de code délicate se confie à un sous-agent `sonnet` demandé explicitement.
- Archivage : `git mv docs/plans/123-mz-brosse-pression-pneu docs/plans/archives/`, puis correction des liens qui citent le plan, dont la fiche `docs/plans/etudes/cadrage-mz-brosse-pression-pneu.md` (statut « fait, plan 123 »).
- Essai en jeu, avant la fusion et fait par l'utilisateur : IndyCar à Long Beach et Porsche 992 GT3 R à Imola. La direction doit s'alléger avant la limite avant, et devenir plus légère à mesure que les pneus chauffent et que la pression monte.
- Critère de sortie : contrôles en succès, plan archivé, puis commit.
