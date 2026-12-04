# Prompt 10 — Finalisation

Modèle : Haiku, thinking low

- Objectif : documentation, validation complète, archivage. Aucune fonctionnalité ; une correction de code délicate est confiée à un sous-agent `sonnet`.
- Documentation : `README.md` (liste des circuits, ~75), `content/stages/README.md`, `docs/import-circuit-assetto-corsa.md`, `src/RacingGame.Physics.Headless/README.md` (~178, circuits livrés) ; retirer toute mention devenue fausse « Imola et Sebring ».
- Validation : suite headless complète puis `./tools/verify-quick.ps1` complet (`AGENTS.md`), avec `$env:RACINGGAME_GODOT = 'C:\Projets\RacingGame\Godot_exe\Godot_v4.7.2-stable_mono_win64_console.exe'`. Échec : vérifier s'il existe sur `main`.
- Compte rendu : liste des essais en jeu restants : tour complet à la 911 Cup (départ, chrono, passages) ; relevés à fond et à mi-vitesse (voiture posée, ni saut ni FFB qui tremble, talonnage) ; stations signalées par le prompt 06 ; zones hors piste ; murs ; palmiers ; cadence en préréglage Haut 3440×1440 (si trop basse : réimport avec `-Exclude` élargi à crowds, grass, marshals, après accord).
- Après fusion, rappeler : `./tools/content/sync-assets.ps1` depuis le dépôt principal.
- Archivage : checklist de `docs/plans/README.md`.
