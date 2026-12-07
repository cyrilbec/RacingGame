# Prompt 04 — Godot applique les réglages fins

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-godot.md](contrat-godot.md).

- Objectif : tout le contrat Godot, collision et fondu des particules du plan 81 compris (les réglages appliqués par l'hôte sont au prompt 06). Ne pas modifier `RenduReglagesScenarios.cs` ni ses attentes ; une attente fausse = `Bloqué (échec : …)`.
- Fichiers de départ (dans `src/clients/RacingGame.Client.Godot/`) :
  - nouveau `Assembly/RenderSettingsApply.cs` ;
  - `Assembly/RenderQualitySettings.cs` (`Apply` ~122-140 : appel en dernier ; `VegetationLodDistances` ~110 : facteur de `VegetationDistance`) ;
  - `Assembly/WorldEnvironmentBuilder.cs` (~60, `SdfgiEnabled`, `SdfgiCascades` : laisser, la surcharge passe après dans `Apply`) ;
  - `Track/GrassBlades.cs` (`Refresh` ~217-219 : facteur de `GrassDensity`) ;
  - `Vehicle/VehicleTireEmissions.cs` (`SoilLanding`), `Gameplay/SprayView.cs` (matériaux des particules) : état laissé par le plan 81.
- Règles : lire par `ClientHost.Services.Render.RenderSetting` seulement (frontière) ; valeurs relues une fois, mises en cache comme `RenderQualitySettings.Current` ; `Auto` ne change rien ; les interrupteurs d'effets gardent la priorité (un effet coupé reste coupé).
- Scénarios d'itération : `RG_ONLY=rendu :|frontière :|vocabulaire` ; build Godot du client (`dotnet build` du projet du client).
- Critère de sortie : plus aucune ligne Godot dans l'échec de « rendu : réglages traités par les deux clients » ; frontière verte ; la ligne `RG_RENDER_SETTINGS` est écrite au démarrage (lecture du code ; pas d'essai en jeu par l'agent).
