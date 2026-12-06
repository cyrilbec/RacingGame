# Prompt 06 — Finalisation

Modèle : Haiku, thinking low

Contrats à lire : [contrat-regles.md](contrat-regles.md), [contrat-preuves.md](contrat-preuves.md).

- Objectif : validation complète et archivage. Pas de nouvelle fonctionnalité. Aucun Godot lancé (build du client seulement).
- Contrôle d'abord : `RG_ONLY=dégâts lus par les deux clients|dégâts des adversaires|champs consommés (Unreal)` : trois PASS ; la sortie de D donne le nombre de décisions en attente. Contrôle 7 du contrat-preuves : `git diff --stat` vide sur `Host`, `Physics`, `Session`, `Host.Native` ; sinon arrêter et le dire (banc obligatoire).
- Validation : suite headless complète (commande de la section « Validation » d'`AGENTS.md`), `./tools/verify-quick.ps1 -HeadlessOnly` depuis la racine du worktree, `python -I tools/check_plans.py`, build Godot, `./tools/unreal/build.ps1` et `test.ps1` si Unreal est présent (sinon `AVERT`). Pas de `-Client all` : il lance Godot. Une correction délicate passe par un sous-agent `sonnet`.
- Archivage : checklist de fin de plan de `docs/plans/README.md`. Compte rendu : les « Essai final » du contrat-preuves, les décisions utilisateur U1, U2… (énoncé, ce qu'elles changent), les `Bloqué (décision)` éventuels.
