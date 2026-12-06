# Prompt 09 — Finalisation

Modèle : Haiku, thinking low

Contrats à lire : [contrat-preuves.md](contrat-preuves.md), [contrat-regles.md](contrat-regles.md).

- Objectif : validation complète et archivage. Pas de nouvelle fonctionnalité. Aucun Godot ni Unreal lancé (build du client Godot seulement).
- Contrôle d'abord : `RG_ONLY=client de référence` : quatre PASS. Sinon, une question ouverte (`Bloqué (décision : …)`) reste : arrêter, lister les besoins au compte rendu.
- Documentation : `docs/contrat-client.md` aligné sur l'état final (version d'API et de `FrameView`, champs ajoutés, commande `tools/reference_client/run.ps1`, exemptions du rapport) ; `src/RacingGame.Host/README.md` et `docs/portage-moteur.md` (versions) à jour ; `tools/README.md` : `tools/reference_client/` indexé ; `src/RacingGame.Physics.Headless/README.md` : les quatre scénarios et la durée ajoutée à la suite. `python -I tools/check_docs.py` sans erreur.
- Validation : suite headless complète (commande de la section « Validation » d'`AGENTS.md`, durée notée) ; build du client Godot ; si l'hôte a changé (version prise ou champ ajouté), banc (`--bench`, un contrôle à la fois, rien d'autre sur la machine ; un `AVERT` de cadence se signale) ; `./tools/verify-quick.ps1 -HeadlessOnly` depuis la racine du worktree ; `python -I tools/check_plans.py`. Pas de `-Client all` (il lance Godot). Une correction délicate passe par un sous-agent `sonnet`.
- Archivage : checklist de fin de plan de `docs/plans/README.md`. Compte rendu : les « Essai final » du `contrat-preuves.md`, les questions ouvertes de `contrat-manques.md` (export nouveau, règle à déplacer), la version prise, la correction à reporter dans les plans 72 (renvoi vers `docs/contrat-client.md`, `tools/reference_client/` comme troisième client des jetons interdits) et 73 (ordre de campagne).
