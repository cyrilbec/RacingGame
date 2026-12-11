# Prompt 05 — Levée de la dérogation et finalisation

Modèle : Haiku, thinking low (mécanique, documentation, validation).

Contrats à lire : [contrat-trackside.md](contrat-trackside.md).

- Objectif : lever la dérogation Unreal, faire pointer les besoins vers la nouvelle lecture, corriger la doc périmée, et finaliser.
- Fichiers de départ :
  - `src/RacingGame.Physics.Headless/FrontiereCouvertureScenarios.cs:19-21` : retirer l'entrée `rg_host_trackside_objects` de `UnrealDerogation` (la table reste vide si aucune autre entrée).
  - `tools/reference_client/besoins.json:570-594` : le besoin `bordpiste.poses` doit lire `rg_host_trackside_bindings` en plus, et l'appel Unreal doit être pris en compte ; `tools/reference_client/rg_tampons.py:72-78` : ajouter l'appel du nouvel export comme pour l'ancien.
  - `docs/ARCHITECTURE.md:25` (« 57 exports » → 60) et `:73` (« API C 19 » → 25).
- Validation : `python -I tools/reference_client/rg_besoins.py --verifier` (ou le script de vérification de besoins existant) doit donner zéro non classé ; `RG_ONLY=aucune exception sans plan` et `RG_ONLY=couverture` doivent passer.
- Finalisation : `python -I tools/check_plans.py` sans erreur ; suite headless complète (`AGENTS.md`). Ne pas lancer `./tools/verify-quick.ps1` complet : des échecs préexistants (physique, ABS, pluie) le feraient échouer sans rapport avec ce plan ; le signaler dans le compte rendu.
- Critère de sortie : contrôle « aucune exception sans plan » vert ; suite headless complète : seuls les échecs préexistants restent, listés. Commit `docs(plan 111): levée de la dérogation Unreal`.
