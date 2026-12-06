# Prompt 08 — Finalisation

Modèle : Haiku, thinking low

- Objectif : documentation, validation complète, archivage. Pas de nouvelle fonctionnalité.
- Documentation : `docs/ARCHITECTURE.md` (ligne `RacingGame.Frontend` du tableau des modules : « descriptions de scène » ; « Chemins de présentation » : une ligne « Scène statique »), `src/RacingGame.Frontend/README.md` s'il existe, `src/clients/RacingGame.Client.Unreal/README.md` (lignes « Sols et feuillage », « Herbe en brins », « Arbres 3D », « Caméras » : la description remplace les règles recopiées et `model.tscn`), `src/RacingGame.Host/README.md` (version d'API 15).
- Validation : suite headless complète, puis `./tools/verify-quick.ps1 -Client all` depuis la racine du worktree. Une correction de code délicate passe par un sous-agent `sonnet`.
- Archivage : checklist de fin de plan de `docs/plans/README.md`.
- Compte rendu : essais en jeu restants (Imola et Sebring sous Godot, Sebring sous Unreal après `./tools/unreal/prepare.ps1 -Force`), et `prepare.ps1` à lancer avant de proposer l'essai Unreal.
