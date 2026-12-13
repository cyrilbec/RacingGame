# Prompt 10 — Finalisation

Modèle : Haiku, thinking low

- Documentation : `docs/ARCHITECTURE.md` (option `simulation.tireBarriers` si la liste des options y figure ; modèle de barrière avec hystérésis s'il y est décrit) et le README de `tools/content/trackside/` s'il existe (option `--auto-link tireBarrier`). Grep des titres, retouches ciblées.
- Validation : suite headless complète, puis `./tools/verify-quick.ps1` complet. Correction de code délicate : sous-agent `sonnet` demandé explicitement.
- Archivage selon `docs/plans/README.md`, « Fin de prompt et fin de plan ».
- Essais en jeu à demander à l'utilisateur, option activée : Sebring, frontal ~100 km/h contre `sebring-tires-5418` (décélération progressive, pas de rebond sec), puis ~50 et ~150 km/h ; une pile de pneus de Daytona ; option coupée : les mêmes pneus redeviennent rigides.
- Critère de sortie : suite et `verify-quick` verts, plan archivé.
