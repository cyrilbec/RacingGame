# Prompt 13 — Finalisation

Modèle : Haiku, thinking low

Contrats à lire : [contrat-essais-oreille.md](contrat-essais-oreille.md).

- Objectif : documentation, validation complète, archivage. Aucune fonctionnalité nouvelle ; une correction de code délicate est confiée à un sous-agent `sonnet`.
- Documentation : `src/RacingGame.Audio/README.md` (retirer « un impact de roue n'a pas de son dédié » ~l.11 ; sections chocs, frottement, réverbération, `audio.json`, `acoustics-tuning.json`) ; `content/stages/README.md` (déjà touché au prompt 09 : relire seulement) ; `docs/ARCHITECTURE.md` seulement si un flux nouveau doit y figurer (événements de choc Session → Audio).
- Validation : suite headless complète, puis `./tools/verify-quick.ps1` complet depuis la racine du worktree (règle de `AGENTS.md`).
- Archivage et liens : checklist de fin de plan de `docs/plans/README.md`.
- Compte rendu à l'utilisateur : toutes les sections de `contrat-essais-oreille.md`, avec les tronçons couverts lus dans les Acquis du prompt 09 ; nombre d'échantillons présents dans `content/audio/impacts/` (si 0 : la couche froissement reste muette tant qu'ils ne sont pas déposés) ; chiffres du banc du prompt 12.
- Critère de sortie : tout vert, plan archivé, commit fait.
