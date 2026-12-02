# Prompt 01 — Relevé des sources d'options

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-options.md](contrat-options.md), [contrat-session.md](contrat-session.md).

- Objectif et périmètre : rendre les contrats exécutables sans recherche. Aucun code de production ; seuls les deux contrats changent (et « Acquis » proposé). Les noms de l'hôte (plan 22) sont déjà recalés dans les contrats.
  - Préalable : `feature/launcher` tirée de `main` à jour.
  - `contrat-options.md` : remplir chaque `R` (niveaux ABS et TC, application de `car.damage`, cartes moteur hors partie, constantes de `view.*`) par un symbole et son fichier. Pour chaque « à créer » : magasin d'origine et chemin actuel d'écriture (touches cockpit pour ABS, TC, répartition, cartographie ; `SimulationSettings` pour la fréquence), et signature du membre à ajouter à `HostSettings`.
  - `contrat-session.md` : liste exacte des fichiers et dossiers de `user://` copiés par `CopyMissing` (magasins JSON, `controls/`, rejeux) ; ordre entre `CopyMissing` et `LegacySettingsImporter.Run`.
  - Relever pour les prompts 06 et 07 : membres de démarrage du menu (`VehicleSelectionMenu.StartStage` ~304, `RacingGameRoot.EnterWithPackages` ~56) et, pour chacun des scripts `tools/*.gd` qui instancient le menu (16 au 2026-12-02), les nœuds pilotés (à mettre dans « Acquis » proposé, 3 lignes au plus).
- Fichiers de départ : `src/RacingGame.Host/HostSettings.cs` (vues ~44-72, `HostSettings` ~81), `src/RacingGame.Host/HostSettings.Catalogs.cs` (~11-43), `src/RacingGame.Client/Vehicle/VehicleSelectionMenu.cs`, `src/RacingGame.Frontend/Settings/`, `src/RacingGame.Controls/VehicleSettings.cs`, `src/RacingGame.Client/Assembly/LegacySettingsImporter.cs`.
- Une option sans source : la noter « à créer » avec le magasin d'origine ; ne pas l'inventer.
- Scénarios d'itération : aucun ; fin de prompt : `python -I tools/check_plans.py`.
- Critère de sortie : plus aucun `R` seul dans les contrats ; chaque « à créer » a un magasin et une signature.
