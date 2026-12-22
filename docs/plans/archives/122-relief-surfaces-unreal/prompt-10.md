# Prompt 10 — Finalisation

Modèle : Haiku, thinking low

- Objectif : documentation, contrôles ciblés de l'ensemble, archivage.
- Documentation :
  - `src/clients/RacingGame.Client.Unreal/README.md` : une puce « Relief des surfaces » (réglages 37 et 38, jumeaux `_Kerb`, voie retenue pour les sols d'après l'acquis 06, forçages `-rgrelief=` et `-rgkerbs=`, bloc `stageRender.kerbs` et `displacement`) ; liste « Sans effet sous Unreal » inchangée ;
  - même README, puce « Planche de rendu » : `-Views relief` et `tools/unreal/compare-captures.ps1` ;
  - `docs/plans/archives/cadrage-relief-surfaces-unreal.md` : statut « décidé (C) — réalisé par le plan 122 ».
- Contrôles ciblés de l'ensemble (pas la suite complète) : `RG_ONLY=dents|natif : description de scène|natif : hauteurs des dents|frontière` ; `./tools/unreal/build.ps1` ; `./tools/unreal/test.ps1`. Une correction de code délicate : la confier à un sous-agent `sonnet`.
- Archivage : procédure de `docs/plans/README.md`, « Fin de prompt et fin de plan ».
- Critère de sortie : tous les prompts `Fait`, contrôles verts, plan archivé.
- Essai en jeu à proposer ensuite (`/launch-plan`, Finalisation) : Sebring, Porsche 992 GT3 Cup, Haut, soleil bas ; vue capot et intérieure sur les vibreurs (dents visibles et en phase avec le FFB) ; à l'arrêt en vue rasante, gravier, terre et murs en relief ; ni fissure, ni clignotement, ni roue qui flotte ou s'enfonce.
