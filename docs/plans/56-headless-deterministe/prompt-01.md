# Prompt 01 — Suite headless déterministe et efficiente

Modèle : Opus 5.5, thinking high (choix d'architecture du banc, invariants de déterminisme et temps réel ; session principale, pas un sous-agent)

Contrats à lire : [contrat-objectifs.md](contrat-objectifs.md), [contrat-constats.md](contrat-constats.md).

Tu analyses puis transformes `src/RacingGame.Physics.Headless` et son lancement (`tools/verify.ps1`, `tools/verify-quick.ps1`, `tools/rg-only-from-diff.ps1`). Autonomie complète : ne pose pas de question, tranche, consigne la décision et sa raison dans `contexte.md`. Arrêt seulement sur critère atteint, ou blocage qu'aucune option permise ne lève (le décrire précisément).

## Étapes

1. **Référence.** Compiler en Release. Lancer la suite complète deux fois, au repos : inventaire `RG_LIST=1` (par circuit aussi), verdict et durée de chaque contrôle, durée murale. Puis une fois sous charge CPU artificielle. Chiffres dans `contexte.md`.
2. **Audit.** Classer chaque contrôle : déterministe ; dépend de l'horloge, de l'ordonnanceur ou de la charge ; dépend de la machine (cœurs, CPU, culture, fuseau, dossiers, périphériques, FMOD, état laissé par un autre contrôle) ; redondant ou anormalement coûteux. Profiler les 20 plus longs avant d'optimiser.
3. **Conception.** Écrire dans `contexte.md` : taxonomie, séparation suite bloquante / bancs de mesure, injection du temps, lanceur parallèle, gains attendus, ordre des lots.
4. **Réalisation** par lots commités et validés par `RG_ONLY` : lanceur et isolement, déterminisme, temps virtuel, bancs, efficacité, scripts.
5. **Preuve** : le protocole du contrat.
6. **Règles et docs** : `AGENTS.md`, `docs/regles-agents.md`, README headless et `tools/README.md`, `rg-only-map.txt`, skills `.claude/skills/*` concernés, `docs/ARCHITECTURE.md` si une règle change.
7. **Finalisation** : suite complète, `verify-quick.ps1` complet, `check_docs.py`, `check_plans.py`, statut et « Acquis », commit. Ne pas archiver le plan.

## Sous-agents

Libres. Sonnet pour le code délicat, Haiku pour le mécanique ; prompt autonome, borné, compte rendu court. Parallèle seulement sur fichiers disjoints, un seul build à la fois (ou worktrees séparés). `Program.cs` n'a qu'un rédacteur à la fois. Aucune mesure de durée pendant qu'un autre processus travaille. La suite complète et `verify-quick.ps1` ne sont lancés que par toi. Relis leurs diffs : un seuil élargi ou une assertion perdue se refuse.

## Compte rendu final

15 lignes au plus (déroge aux 5 lignes) : durées avant/après ; contrôles avant/après et déplacés au banc ; résultats de la preuve ; règles modifiées ; ce qui n'est pas prouvé (autre CPU, matériel) et la commande à lancer sur une seconde machine ; échecs préexistants ; essais en jeu restants.
