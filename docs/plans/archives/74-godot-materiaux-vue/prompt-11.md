# Prompt 11 — Finalisation

Modèle : Haiku, thinking low

Contrats à lire : [contrat-regles.md](contrat-regles.md), [contrat-preuves.md](contrat-preuves.md).

- Objectif : validation complète, documentation et archivage. Pas de nouvelle fonctionnalité. Ni Godot ni Unreal lancés (build du client seulement).
- Contrôle d'abord : `RG_ONLY=Godot ne lit pas materials_look|rôles de la description|valeurs de la description|Unreal lit la description|rôles et valeurs de la description` : cinq PASS (B sur cinq circuits). Sinon un `Bloqué (décision : …)` de lot est resté : arrêter, lister les champs au compte rendu.
- Documentation : `docs/ARCHITECTURE.md` (« Scène statique » ~115 : rôles et valeurs publiés ; « Frontière client » : lecture de `materials_look.json` réservée à l'hôte, clés R listées), `docs/portage-moteur.md` (description JSON : `roles` et `values`, API C 15 inchangée), `src/RacingGame.Host/README.md`, `src/clients/RacingGame.Client.Godot/Track/README.md` (qui lit quelle clé), `docs/integration-circuit-toolkit.md` et `docs/import-circuit-assetto-corsa.md` (une clé de `materials_look.json` devient un rôle ou une valeur de la description) ; `python -I tools/check_docs.py` sans erreur.
- Validation : suite headless complète (commande de la section « Validation » d'`AGENTS.md`), `./tools/verify-quick.ps1 -HeadlessOnly` depuis la racine du worktree, build du client Godot (commande du contrat-preuves), `python -I tools/check_plans.py`. Pas de banc : la description n'est lue qu'à la composition ; si un diff touche la boucle de l'hôte, le dire et lancer le banc (`--bench`, un contrôle à la fois). Une correction délicate passe par un sous-agent `sonnet`.
- Archivage : checklist de fin de plan de `docs/plans/README.md`. Compte rendu : les « Essai final » du contrat-preuves, les clés R et O de l'inventaire, les entrées `[moteur]` de `UnrealNotRead`, les `Bloqué (décision)` éventuels.
