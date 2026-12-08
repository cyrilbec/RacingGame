# Prompt 11 — Finalisation

Modèle : Haiku, thinking low

- Objectif : documentation, validation complète, archivage. Pas de nouvelle fonctionnalité ; une correction de code délicate est confiée à un sous-agent `sonnet` demandé explicitement.
- Documentation : README du client Unreal (import : Poly Haven, jumeaux `_Scan`, relief, dispersion ; réglages) et du client Godot (variation de l'herbe) ; index de `tools/` (scripts ajoutés) ; crédits Poly Haven liés depuis le README du client Unreal.
- Validation : règle de `AGENTS.md` pour le dernier prompt d'un plan (suite headless complète, puis `./tools/verify-quick.ps1 -Client all` depuis la racine du worktree ; `-ImportAssets` si besoin). Unreal absent : validation Unreal partielle signalée.
- Archivage et liens : `docs/plans/README.md`, checklist de fin de plan (étape 2).
- Essai en jeu à proposer (après `tools/unreal/prepare.ps1` sans rien d'absent) : Imola, Haut puis Ultra : asphalte et vibreurs en relief fin sans roue qui flotte ni s'enfonce, herbe et gravier en relief, abords garnis de cailloux (0, 50, 100, 150 %), feuilles au contre-jour, herbe variée dans Unreal et dans Godot ; matériaux scannés contre d'origine ; coûts : `docs/rendu-unreal-couts.md`.
- Critère de sortie : validations vertes ou échecs préexistants signalés ; plan archivé.
