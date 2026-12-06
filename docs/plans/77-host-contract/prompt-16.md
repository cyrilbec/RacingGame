# Prompt 16 — Finalisation

Modèle : Haiku, thinking low

Contrats à lire : [contrat-preuves.md](contrat-preuves.md), [contrat-regles.md](contrat-regles.md).

- Objectif : validation complète et archivage. Pas de nouvelle fonctionnalité. Aucun Godot ni Unreal lancé (builds seulement).
- Contrôle d'abord : `RG_ONLY=contrat d'hôte` : tous les scénarios PASS (nombre noté). Sinon, arrêter et lister.
- Documentation : `docs/ARCHITECTURE.md` (« Frontière client » : le client ne référence que `RacingGame.Host.Contract`, racines de composition, adaptateur natif, exceptions nommées), `AGENTS.md` (ligne « Client » : `RacingGame.Host` devient `RacingGame.Host.Contract`, sans autre changement), `src/RacingGame.Host/README.md` (« Surfaces client » : interfaces), nouveau `src/RacingGame.Host.Contract/README.md` (règles du contrat, ajout d'un champ ou d'une interface), `src/RacingGame.Host.Native/README.md` et `tools/native/README.md` (adaptateur, racine, fumée), `docs/portage-moteur.md`, `docs/contrat-client.md` s'il existe, `src/RacingGame.Physics.Headless/README.md` (scénarios « contrat d'hôte »), `tools/README.md`. `python -I tools/check_docs.py` sans erreur.
- Validation : suite headless complète (commande de `AGENTS.md`, durée notée) ; build du client Godot ; `./tools/native/publish-host.ps1` puis `python -I tools/native/smoke-host.py` ; `./tools/unreal/build.ps1` (Unreal absent : `AVERT`) ; banc (`--bench`, un contrôle à la fois, rien d'autre sur la machine, `exclusif machine`) : `AVERT` de cadence signalé, `FAIL` corrigé ; `./tools/verify-quick.ps1 -HeadlessOnly` depuis la racine du worktree ; `python -I tools/check_plans.py`. Pas de `-Client all`. Une correction délicate passe par un sous-agent `sonnet`.
- Archivage : checklist de fin de plan de `docs/plans/README.md`. Compte rendu : « Essai final » du `contrat-preuves.md`, Q1 à Q3 de `contexte.md`, durée de la suite, résultat du banc, et les corrections à reporter dans les index des plans 72 (contrôle du contrat) et 76 (`docs/contrat-client.md`, `tools/reference_client/`).
