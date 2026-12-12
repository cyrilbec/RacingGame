# Prompt 08 — Finalisation

Modèle : Haiku, thinking low

- Documentation : `docs/ARCHITECTURE.md`, section « Règles de threads » (une puce : rôles déclarés par `ThreadAffinity.Enter`, assertions `Conditional("RG_THREAD_CHECKS")`, absentes du build livré, scénario « threads : affinité ») et tableau « Threads » (rôle `ThreadRole` de chaque ligne) ; `src/RacingGame.Physics.Headless/README.md` (scénario « threads : affinité », si le README liste les scénarios). Grep des titres, retouches ciblées. Limites à écrire : rôles non exercés en headless (Acquis du prompt 01).
- Validation : suite headless complète puis `./tools/verify-quick.ps1` complet. Correction de code délicate : sous-agent `sonnet` demandé explicitement.
- Archivage selon `docs/plans/README.md`, « Fin de prompt et fin de plan ».
- Essai en jeu à demander à l'utilisateur, client Godot lancé depuis l'éditeur (Debug, assertions actives) : une spéciale avec adversaires, FFB branché, son FMOD, pause, rejeu, launcher lié ; aucune `ThreadAffinityException` dans la console.
- Critère de sortie : suite et `verify-quick` verts, plan archivé.
