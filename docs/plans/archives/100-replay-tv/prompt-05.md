# Prompt 05 — Finalisation

Modèle : Haiku, thinking low

- Objectif : documentation, validation complète, corrections éventuelles, archivage. Aucune nouvelle fonctionnalité.
- Documentation : là où les caméras de replay sont décrites (`grep -rn "replay-cams\|rgreplaycams" src/clients/*/README.md`), lister les six plans.
- Validation : suite headless complète, `./tools/verify-quick.ps1 -Client all` ; banc (`--bench`) car `RacingGame.Host` a changé. Une correction délicate va à un sous-agent `sonnet`.
- Clôture : `docs/plans/README.md`, « Fin de prompt et fin de plan ».
- Essai en jeu à demander (après `./tools/unreal/prepare.ps1`) : un replay complet sur une spéciale en forêt et une vallonnée, avec deux voitures ; vérifier arbres devant les postes, rythme du montage, caméra de roue hors carrosserie.
