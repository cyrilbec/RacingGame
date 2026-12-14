# Prompt 10 — Finalisation

Modèle : Haiku, thinking low

Contrats à lire : [contrat-caracterisation.md](contrat-caracterisation.md).

- Objectif : documentation, contrôles ciblés d'ensemble, archivage. Aucune nouvelle fonctionnalité ; une correction de code délicate se confie à un sous-agent `sonnet`.
- Documentation (titres par grep, puis section utile) :
  - `docs/ARCHITECTURE.md` (règle « Solveur » : composants sous `Components/<Domaine>/`, espaces de noms par domaine, RG2005 inter-domaines, `MinimumComponents`) ;
  - `src/RacingGame.Physics/README.md` : tableau des composants (`DifferentialModel`, `BrakeModel`, `TireTangentModel`, `SuspensionForceModel`, `SteeringModel`, `SpoolDifferential`), chemins `Components/…`, phrase « freins, différentiels … restent dans le cœur » corrigée ; `docs/aerodynamics.md`, `docs/degats.md`, `docs/ARCHITECTURE-GLOBALE.md` : chemins `Simulation/` ;
  - `src/RacingGame.Physics.Headless/README.md` : `composants-m1.json`, `--update-characterization`, scénarios `pont bloque` ;
  - `docs/plans/etudes/audit-physique-modulaire.md` : étapes 2 et 3 faites ; `docs/plans/etudes/cadrage-refactorisation-composants-physiques.md` : second plan fait (121), inertie de roue toujours à deux valeurs (à signaler à l'utilisateur).
- Contrôles : `python -I tools/check_docs.py`, `python -I tools/check_plans.py`, puis scénarios ciblés d'ensemble : `RG_ONLY="Empreinte du mode nouveau|caractérisation des composants|zéro allocation|instantané|architecture|composant|GearboxKind dans le pas|solveur appelle une classe de présentation|présentation atteint le solveur|pont bloque|autobloquant à rampes|freins :|direction IndyCar|cinématique de suspension|json : configuration"`. Pas de suite complète (`AGENTS.md`) : proposer à l'utilisateur de la lancer.
- Archivage selon `docs/plans/README.md`, « Fin de prompt et fin de plan ».
- Essai en jeu, à demander à l'utilisateur avant fusion :
  - Porsche 992 GT3 R à Imola, puis IndyCar : conduite et volant strictement inchangés ;
  - frein à main et sortie de virage sous gaz sans différence ressentie.
- Critère de sortie : docs à jour, contrôles passés, plan archivé.
