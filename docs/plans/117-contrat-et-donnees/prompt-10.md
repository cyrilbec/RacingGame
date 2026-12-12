# Prompt 10 — Finalisation

Modèle : Haiku, thinking low

- Documentation : `docs/ARCHITECTURE.md`, « Données et code » (une puce : chaque JSON de `content/` porte `version`, a un schéma et passe `tools/content/validate_content.py`, vérifié par `verify-quick` ; constantes en miroir vérifiées par « constantes : source unique ») ; `tools/content/README.md` s'il existe (scripts `inventory_content.py`, `list_mirrored_constants.py`, `validate_content.py`) ; README de l'hôte (procédure `PublicAPI` déjà ajoutée au prompt 03 : vérifier le lien). Grep des titres, retouches ciblées.
- Fin de plan : passer les lignes de `PublicAPI.Unshipped.txt` dans `PublicAPI.Shipped.txt` (règle du contrat de politique, citée dans `docs/ARCHITECTURE.md`).
- Validation : suite headless complète puis `./tools/verify-quick.ps1` complet. Correction de code délicate : sous-agent `sonnet` demandé explicitement.
- Archivage selon `docs/plans/README.md`, « Fin de prompt et fin de plan ».
- Essai à demander à l'utilisateur : lancer une partie sur chaque spéciale avec deux véhicules différents, tout le contenu se charge (aucun changement de comportement attendu). Signaler le conflit attendu sur `content/vehicles/indycar_2026_road/vehicle.json` si ses modifications locales de `main` ne sont pas encore commitées.
- Critère de sortie : suite et `verify-quick` verts, plan archivé.
