# Prompt 07 — Finalisation

Modèle : Haiku, thinking low

- `src/clients/RacingGame.Client.Unreal/README.md` : une section « Latence et affichage » avec les quatre réglages du lanceur, leur « Préréglage » et la ligne `RG_PERF` (journal `Saved/Logs/RacingGame.log`).
- Validations de fin de plan (`AGENTS.md`), avec `./tools/verify-quick.ps1 -Client all` ; banc non requis (ni boucle temps réel ni FFB). Puis `./tools/unreal/prepare.ps1` sans rien d'absent ni de périmé.
- Archiver le plan (`docs/plans/README.md`), puis demander l'essai en jeu Unreal, lancé depuis le lanceur :
  1. Même tour avec Reflex « Coupé » puis « Actif » : ressenti au volant et `latence_ms`.
  2. Résolution dynamique à 120 i/s : netteté, `image_ms`, `ecran_pct`.
  3. De nuit, MegaLights coupé puis actif : bruit, traînées derrière les phares, `gpu_ms`.
  4. HDR Windows activé, « Sortie HDR » 1000 nits : image, HUD, tableau de bord, rétroviseurs.
- Compte rendu : fichiers, contrôles, essais restants.
