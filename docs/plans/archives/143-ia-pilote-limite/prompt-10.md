# Prompt 10 — Finalisation

Modèle : Haiku, thinking low

- Contrôles, une fois chacun, machine au repos pour le banc :
  - `./tools/test.ps1 -Palier unit,architecture` ;
  - `./tools/test.ps1 -Palier reference` ;
  - `./tools/test.ps1 -Palier e2e` ;
  - `./tools/test.ps1 -Palier bench`. Un `AVERT` se confirme par un second passage avant d'être signalé.
  - Jamais `verify.ps1`, `verify-quick.ps1` ni `-Palier tout`.
- Un échec se compare à `HEAD` du début du plan dans un worktree séparé, jamais par `git stash`. S'il est préexistant : le signaler sans le corriger. Une correction délicate est rendue à l'orchestrateur, pour un sous-agent Sonnet.
- Documentation, par sections ciblées :
  - `src/RacingGame.AI/README.md` : « Pilote à la limite » (dans le jeu, parts, reprise, consignes imposées, pluie), « Rythme des adversaires » (trois crans, niveau) et « Limites actuelles » ;
  - `src/RacingGame.Race.Server/README.md` : sources de lignes et d'enveloppes, repli, cache, révisions ;
  - `src/RacingGame.DevTools/README.md` : `--ai-envelopes` et `--ai-limit` ;
  - `src/RacingGame.Host/README.md` : sens de `session.aiLevel` ;
  - `content/vehicles/README.md` et `content/stages/README.md` : dossiers `ai/`, et quand régénérer ;
  - `docs/ARCHITECTURE.md` : une ligne si une règle ou un module a changé ;
  - `docs/mesures/ia-rythme-reel.md`, § 8.6 : renvoi vers `docs/mesures/ia-pilote-limite.md` à la place de la liste ;
  - `docs/mesures/ia-lignes.md` : préciser qu'il décrit le pilote historique.
- `docs/regles-agents.md` : une ligne pour dire quand augmenter une révision de `LimitRevisions` et comment régénérer.
- Archivage : `git mv` du dossier du plan vers `docs/plans/archives/`, liens relatifs corrigés, `python -I tools/check_docs.py` et `python -I tools/check_plans.py` sans erreur, commit.
- Critère de sortie : contrôles passés ou échecs préexistants nommés ; documentation à jour ; plan archivé ; essai en jeu de l'index rappelé dans le compte rendu.
