# Prompt 09 — Finalisation

Modèle : Haiku, thinking low

- Objectif : banc, documentation, validation complète, archivage. Pas de nouvelle fonctionnalité.
- Vérifier que `PendingPlan68` est vide, puis la supprimer de `src/RacingGame.Physics.Headless/FrontiereClientScenarios.cs`.
- Banc obligatoire (hôte modifié) : commande de la section « Validation » d'`AGENTS.md` avec `--bench`, un contrôle à la fois ; signaler tout `AVERT` de cadence.
- Unreal : `./tools/unreal/build.ps1` puis `./tools/unreal/test.ps1` (le client n'est que recompilé contre l'en-tête v14) ; Unreal absent : le signaler.
- Documentation : `docs/ARCHITECTURE.md` (« Chemins de présentation » : publieurs `Surface`, `Hud`, `Dashboard`, `WeatherFx`, `Effects`, `CameraDirector` ; « Couplages à surveiller » si besoin), `src/RacingGame.Host/README.md` (« Ajouter un champ à FrameView » : version 11, API 14 ; publieurs), `docs/portage-moteur.md` (version d'API), `src/clients/RacingGame.Client.Godot/README.md` (`--replay-cams`).
- Validation : suite headless complète puis `./tools/verify-quick.ps1` complet depuis la racine du worktree. Une correction de code délicate passe par un sous-agent `sonnet`.
- Archivage : checklist de fin de plan de `docs/plans/README.md`. Compte rendu : essais en jeu restants (prompts 03 à 08), avec la Porsche 992 Cup à Imola, en sec puis en pluie.
