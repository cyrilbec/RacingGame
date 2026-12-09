# Prompt 04 — Finalisation

Modèle : Haiku, thinking low

- Objectif : documentation, validation complète, corrections éventuelles, archivage. Aucune nouvelle fonctionnalité.
- Documentation : là où le réglage « mouvements de vue » est décrit (`grep -rni "mouvements de vue" src/clients docs/*.md README.md`), dire qu'il règle aussi les secousses et la poursuite.
- Validation : suite headless complète, `./tools/verify-quick.ps1 -Client all` ; banc (`--bench`) car `RacingGame.Host` a changé. Une correction délicate va à un sous-agent `sonnet`.
- Clôture : `docs/plans/README.md`, « Fin de prompt et fin de plan ».
- Essai en jeu à demander (après `./tools/unreal/prepare.ps1`) : gravier bosselé, saut, freinage, trois vues, réglage à 0, 100 et 200 % ; signaler toute gêne ou tout tremblement à l'arrêt.
