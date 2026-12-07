# Prompt 08 — Finalisation

Modèle : Haiku, thinking low

Contrats à lire : [contrat-regles.md](contrat-regles.md), [contrat-preuves.md](contrat-preuves.md).

- Objectif : validation complète et archivage. Pas de nouvelle fonctionnalité. Aucun Godot lancé (build du client seulement).
- Contrôle d'abord : `RG_ONLY=aucune exception transitoire|champs lus par les deux clients|Godot lit les réglages` : trois PASS. Sinon, un `Bloqué (décision : …)` de lot est resté : arrêter, lister les champs au compte rendu.
- Nettoyage : supprimer la constante `TransitionReason` et son commentaire de `FrontiereClientScenarios.cs` si elle n'est plus utilisée ; lignes des tables et `src/RacingGame.Host/README.md` (section sur les exceptions de « champs consommés », ~24) alignées sur « une exception nomme le plan qui la supprime ».
- Validation : suite headless complète (commande de la section « Validation » d'`AGENTS.md`) puis `./tools/verify-quick.ps1 -HeadlessOnly` depuis la racine du worktree, `python -I tools/check_plans.py`. Pas de `-Client all` : il lance Godot. Une correction délicate passe par un sous-agent `sonnet`. Pas de banc : l'hôte n'est pas modifié ; si un lot l'a modifié, le dire et lancer le banc (`--bench`, un contrôle à la fois).
- Archivage : checklist de fin de plan de `docs/plans/README.md`. Compte rendu : les « Essai final » du contrat-preuves, les classes O et X de l'inventaire (champs lus par aucun client ; lectures de `materials_look.json` par regex dans Godot) comme plans à écrire, les `Bloqué (décision)` éventuels.
