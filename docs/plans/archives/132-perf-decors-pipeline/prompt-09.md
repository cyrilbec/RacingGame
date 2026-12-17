# Prompt 09 — Finalisation

Modèle : Haiku, thinking low

Contrats à lire : [contrat-preuves.md](contrat-preuves.md).

- Objectif : documentation générale, contrôle d'ensemble, archivage. Aucune nouvelle fonctionnalité.
- Fichiers de départ : `docs/ARCHITECTURE.md` (section « Frontière client » : plan de regroupement du décor publié par la description de scène, appliqué par Godot au chargement et par Unreal à l'import ; seuil `SmallSceneryMeters` du cœur), `src/clients/RacingGame.Client.Godot/Track/README.md` (section du décor : `StageSceneryBatching`, réglage `GodotSceneryBatching`, interaction avec `GodotSceneryDistance` et les occulteurs), `src/RacingGame.Frontend/README.md` si présent, `src/clients/RacingGame.Client.Unreal/README.md` (import du décor), `tools/README.md` (`compare-captures.ps1`, option `-Set` des captures).
- Si le plan 131 a été fusionné depuis (`git log` de `Track/StageVisualLoader.cs`) : revérifier l'ordre d'application dans `StageVisualLoader.Load` (regroupement avant les remplacements de matériau et les ombres précalculées) ; écart = `Bloqué (échec : ordre d'application)`.
- Documentation : état actuel sans historique ni numéro de plan.
- Contrôle : `./tools/test.ps1 -Palier unit,architecture`, `./tools/test.ps1 -Palier docs`, `python -I tools/check_plans.py`. Pas de `verify.ps1`, de `verify-quick.ps1` ni de suite headless complète : le dire. Une correction de code délicate : `Bloqué (échec : …)`.
- Vérifier chaque ligne de `contrat-preuves.md` (preuves 1 à 11) : sortie attendue présente dans « Acquis » de l'index, sinon `Bloqué`. Reporter l'essai final du contrat dans l'index sous « Essai en jeu ».
- Archivage selon `docs/plans/README.md` (« Fin de prompt et fin de plan ») : tous les prompts `Fait`, `git mv` du dossier vers `docs/plans/archives/`, liens corrigés, commit.
