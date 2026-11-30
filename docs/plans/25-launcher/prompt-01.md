# Prompt 01 — Recalage sur le plan 22 et relevé

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-options.md](contrat-options.md), [contrat-session.md](contrat-session.md).

- Objectif et périmètre : rendre les contrats exécutables sans recherche. Aucun code de production ; seuls les deux contrats changent (et « Acquis » proposé).
  - Préalable : le plan 22 est archivé dans `main` (`docs/plans/archives/22-frameview-unique/`) ; sinon `Bloqué (plan 22 non mergé)`. `git rebase main` sur `feature/launcher`.
  - Remplacer chaque `⟨…⟩` par le nom réel, d'après la section « Acquis » de l'index archivé du plan 22 et `src/RacingGame.Host` : façade de réglages, catalogues de véhicules et de spéciales, jumelle de `ReplayConditions`, DTO de réglages utilisateur.
  - Ajouter au tableau « Groupes et options » une colonne « Source » : pour chaque option, le membre de la façade ou du magasin qui lit et écrit la valeur, et la constante de bornes et de défaut (fichier, symbole). Remplir chaque `R` : bornes et défaut du carburant et de la masse du pilote, ids des préréglages constant et aléatoire, défaut d'eau initiale, application de `car.damage`.
  - `contrat-session.md` : liste exacte des fichiers et dossiers de `user://` copiés par `CopyMissing` (magasins JSON, `controls/`, rejeux) ; ordre entre `CopyMissing` et l'import des `.cfg`.
  - Relever pour les prompts 06 et 07 : membres de démarrage du menu issus du plan 22, et les scripts `tools/*.gd` qui instancient le menu, avec les nœuds pilotés (à mettre dans « Acquis » proposé, 3 lignes au plus).
- Fichiers de départ : `docs/plans/archives/22-frameview-unique/index.md`, `src/RacingGame.Host/` (fichiers `HostSettings*`), `src/RacingGame.Client/Vehicle/VehicleSelectionMenu.cs`, `src/RacingGame.Frontend/Settings/`, `src/RacingGame.Controls/VehicleSettings.cs`, `src/RacingGame.Client/Assembly/LegacySettingsImporter.cs`.
- Une option sans source après le plan 22 : la noter « à créer » avec le magasin d'origine ; ne pas l'inventer.
- Scénarios d'itération : aucun ; fin de prompt : `python -I tools/check_plans.py`.
- Critère de sortie : plus aucun `⟨` ni `R` seul dans les contrats ; chaque option a une source.
