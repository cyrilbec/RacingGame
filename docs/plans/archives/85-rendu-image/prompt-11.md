# Prompt 11 — Finalisation

Modèle : Haiku, thinking low

- Objectif : documentation, validation complète, archivage. Pas de nouvelle fonctionnalité ; une correction de code délicate est confiée à un sous-agent `sonnet` demandé explicitement.
- Documentation : README du client Unreal et du client Godot (paragraphe des effets graphiques : nouveaux réglages, LUT communes, `tools/look/`) ; `docs/ARCHITECTURE.md` seulement si une règle a changé (sinon rien).
- Validation : règle de `AGENTS.md` pour le dernier prompt d'un plan (suite headless complète, puis `./tools/verify-quick.ps1 -Client all` depuis la racine du worktree ; `-ImportAssets` si des ressources restent à importer). Unreal absent : validation Unreal partielle signalée.
- Archivage et liens : `docs/plans/README.md`, checklist de fin de plan (étape 2).
- Essai en jeu à proposer à l'utilisateur (après `tools/unreal/prepare.ps1` sans rien d'absent) : Imola, Haut puis Ultra, Unreal puis Godot : reflets de la carrosserie et de la piste mouillée, étalonnage « Diffusion » et « Film », aberration et reflets d'objectif face au soleil, rayons dans le brouillard, air chaud derrière l'échappement à pleine charge, profondeur de champ en ralenti et en vue intérieure (lisibilité du tableau de bord), fumée volumétrique en glisse ; chaque réglage changé dans « Graphismes » visible après relance ; coûts : `docs/rendu-unreal-couts.md`.
- Critère de sortie : validations vertes ou échecs préexistants signalés ; plan archivé.
