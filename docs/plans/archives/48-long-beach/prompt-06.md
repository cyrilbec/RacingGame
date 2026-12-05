# Prompt 06 — Finalisation

Modèle : Haiku, thinking low

- Objectif : documentation, validation complète, archivage. Aucune fonctionnalité ; une correction de code délicate est confiée à un sous-agent `sonnet`.
- Documentation : `README.md` (liste des circuits), `content/stages/README.md`, `docs/import-circuit-assetto-corsa.md`, `src/RacingGame.Physics.Headless/README.md` (circuits livrés) ; corriger toute liste de circuits devenue incomplète.
- Validation : suite headless complète puis `./tools/verify-quick.ps1` complet (`AGENTS.md`), avec `$env:RACINGGAME_GODOT = 'C:\Projets\RacingGame\Godot_exe\Godot_v4.7.2-stable_mono_win64_console.exe'`. Échec : vérifier s'il existe sur `feature/daytona` ou `main`.
- Compte rendu : essais en jeu restants : tour complet à la 911 Cup (départ, chrono, passages, stand) ; murs aux endroits visibles, aucune traversée ; vibreurs et zones CARPET ; épingle ; arbres (doublons, palmiers aplatis contre les murs, palmiers 3D du mod gardés) ; défauts listés au prompt 05 ; cadence en préréglage Haut 3440×1440 (si trop basse : allègement par `-Exclude`, après accord).
- Après fusion, rappeler : `./tools/content/sync-assets.ps1` depuis le dépôt principal ; fusion après celle du plan 47.
- Archivage : checklist de `docs/plans/README.md`.
