# Prompt 15 — Finalisation

Modèle : Haiku, thinking low

- Documentation : `docs/ARCHITECTURE.md` (section « Règles » : garde-fous G1-G7, dettes), `AGENTS.md` (règle « Client » : le contrat est `RacingGame.Host.Contract`, garde-fous de compilation), README de `src/RacingGame.Host.Contract` si présent.
- Validation : suite headless complète, `./tools/verify-quick.ps1 -HeadlessOnly`, `./tools/unreal/build.ps1`, banc des contrôles de cadence de l'hôte (`exclusif machine`). Pas de Godot (campagne). Échec : correction par un sous-agent `sonnet` demandé explicitement, sans toucher aux scénarios.
- Essai final à lister pour l'utilisateur (fin de campagne) : aucun essai en jeu propre à ce plan ; Godot doit démarrer avec le chargeur commun.
- Archivage selon `docs/plans/README.md` ; les dettes `[plan 79-…]`/`[plan 80-…]` restent valides (plans actifs).
