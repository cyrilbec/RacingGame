# Prompt 03 — Catalogue par moteur et page « Graphismes » du launcher

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-reglages.md](contrat-reglages.md).

- Objectif : sections « Catalogue et launcher » et « Effets réservés à Godot » du contrat. Ne pas modifier `RenduReglagesScenarios.cs` ni ses attentes ; une attente fausse = `Bloqué (échec : …)`.
- Fichiers de départ :
  - `src/RacingGame.Host/Options/OptionCatalog.cs` (`AllGroups` ~11, `GroupLabels` ~13) : ajouter `render-image`, `render-light`, `render-world` après `render` ;
  - `src/RacingGame.Host/Options/OptionCatalog.Render.cs` (`BuildRender`) : boucle sur `Enum.GetValues<HostRenderSetting>()`, une entrée par réglage (id `RenderSettingTable.OptionId`, groupe et libellé de la table) ; lecture `OptionValue.Of(v == HostRenderSettingValues.Auto ? "auto" : v en texte invariant)` ; écriture `"auto"` → `Auto`, sinon `int.Parse` invariant puis `_settings.SetRenderSetting` ; `Choices` = `auto` « Préréglage » puis ceux de la table ; `Visible = () => RenderSettingTable.AppliesTo(s, _content.Engine)` ; effets : `Visible` faux pour un effet de `GodotOnlyEffects` si `_content.Engine != HostEngine.Godot` ;
  - `src/RacingGame.Launcher/MainWindow.axaml.cs` : `PageList.ItemsSource` (~32) ajoute « Graphismes » en 4e page (index 3, les index 1 et 2 ne bougent pas) ; `BindOptions` (~102) : `"render"` retiré de la page Partie, champ `_graphicsPage = new OptionReader(catalog, ["render", "render-image", "render-light", "render-world"])` ; `ShowPage` (~115) : `3 => _graphicsPage` ; `OnTick` (~136) : `_graphicsPage?.Tick()` comme `_gamePage`.
  - `src/RacingGame.Host/README.md`, section « Options à distance » si elle énumère les groupes.
- Scénarios d'itération : `RG_ONLY=rendu : catalogue|options :|frontière : launcher`.
- Critère de sortie : « rendu : catalogue par moteur » vert ; « options : » et « frontière : launcher » verts ; « rendu : réglages traités par les deux clients » toujours rouge sur les seules lignes Godot et Unreal ; le launcher se construit.
