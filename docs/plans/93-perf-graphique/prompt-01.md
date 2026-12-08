# Prompt 01 — Option du lanceur et transmission aux clients

Modèle : Haiku, thinking medium (plusieurs fichiers, plomberie d'options existante).

Contrats à lire : [contrat-overlay.md](contrat-overlay.md).

- Objectif et périmètre : ajouter l'option booléenne `render.perf_overlay` (défaut `false`) au catalogue d'options de l'hôte, dans le groupe `render`, et la rendre visible dans la page Rendu du lanceur. Pas de logique d'affichage.
- Fichiers de départ :
  - `src/RacingGame.Host/Options/OptionCatalog.cs` (liste `AllGroups`, catalogue des options).
  - `src/RacingGame.Host/Options/RenderSettingTable.cs` (table des réglages de rendu ; constantes de groupe `Image`, `Light`, `World`).
  - `src/RacingGame.Launcher/MainWindow.axaml.cs` ligne ~104 (`_graphicsPage` : groupes `render`, `render-image`, …).
  - `src/RacingGame.Physics.Headless/OptionsScenarios.cs` (liste `Groups` ligne ~21) : scénario à ajouter.
- Écrire d'abord le scénario headless `perf_overlay_option` dans `OptionsScenarios.cs` : l'option existe dans le groupe `render`, défaut `false`, et une valeur `true` est acceptée et relue. Il échoue avant le code.
- Ne pas modifier les seuils des scénarios existants.
- Relever la voie par laquelle les clients lisent les options de groupe `render` (nom exact de la propriété ou du champ) et l'écrire dans « Acquis ».
- Scénarios d'itération : `RG_ONLY=perf_overlay_option` ; `dotnet build src/RacingGame.Launcher` et `dotnet build src/RacingGame.Host`.
- Critère de sortie : le scénario passe ; le lanceur compile ; l'option apparaît dans la page Rendu ; `python -I tools/check_plans.py` sans erreur.
- Commit avec chemins explicites, sans l'index : `feat(render): option performances graphiques dans le lanceur`.
