# Contrat — air et couvertures, de l'hôte à la physique

## Physique

- `src/RacingGame.Physics/Contracts/TireStartConditions.cs` : `public readonly record struct TireStartConditions(float AirTemperatureC = 20f, float BlanketFrontC = 0f, float BlanketRearC = 0f)` ; `IsValid` : air dans [−30, 60], chaque couverture 0 ou [40, 100]. `public static TireStartConditions Optimal(in VehicleSpecs specs, float airC)` : couverture par essieu = (`OptimalMinC` + `OptimalMaxC`)/2 de `specs.GetTireModel(true|false)` (82,5 °C pour une fenêtre 65-100), borné à [40, 100].
- `SimulationSetup` (`src/RacingGame.Physics/Contracts/IVehicleSimulation.cs` l. ~8) gagne le paramètre positionnel final `TireStartConditions? Tires = null`.
- `VehicleSimulator` : la constante `AmbientTireTemperatureC` (`VehicleSimulator.Tires.cs:22`) devient le champ `_tireAirC` (= `Tires?.AirTemperatureC ?? 20f`) ; `ResetVehicle` (`VehicleSimulator.cs` ~154-155) appelle `Reset(_tireAirC, front, rear, blanketFront, blanketRear)` et remplit `_tireTempC` avec la moyenne de surface. `null` ou (20, 0, 0) : identique au bit à aujourd'hui.

## Hôte et session (chemin de `AirTemperatureC` et `TireCompound`)

- `HostConditions` (`src/RacingGame.Host.Contract/HostSettingsData.cs` ~21-31) : `public float? TireBlanketC { get; init; }` (null ou 0 = sans couvertures).
- Jumelle `ReplayConditions` (`src/RacingGame.Session/Replay/ReplayConditions.cs`) : `float TireBlanketC` (paramètre nommé, défaut 0), écrite et relue dans les paramètres du rejeu (clé `tireBlanketC`, absente si 0) ; `IsDefault` exige 0.
- `StageSetup` : `TireBlanketC` porté comme `TireCompound` (`WithConditions`) ; `SessionComposer` (`src/RacingGame.Session/Hosting/SessionComposer.cs` l. ~50 et ~71) passe `Tires: new(stage.Weather.Evaluate(0).AirTemperatureC, b, b)` à la voiture du joueur et aux adversaires.
- Option : `session.tireBlankets`, Integer, 0 ou 40-100 °C, défaut 0, `OptionApply.NextStart`, `InRequest = true`, à côté de `weather.temperature` (`src/RacingGame.Host/Options/OptionCatalog.Weather.cs` ~61, ou `OptionCatalog.Session.cs`) ; bornes dans `OptionBounds` ; stockage `RacingGame.Frontend/Settings` et vue `HostSettingsViews` comme `Temperature` ; `HostSettings.Conditions` (~73-82) remplit `TireBlanketC`.
- Scénarios à suivre : `FrontiereReglagesScenarios` (jumelles, ~44), `OptionsScenarios` (`ExpectedIds` ~23-35, aller-retour `SessionRequest` ~116-135), `FrontiereClientSessions*.cs` (constructions de `HostConditions`). Client Unreal : si un miroir C++ de `HostConditions` existe (`AirTemperatureC` dans `src/clients/RacingGame.Client.Unreal`), y ajouter le champ.

## MLTP et tour optimal

- `LapSimulation.Run` (`src/RacingGame.AI/LapSimulation.cs` ~83-96) : `LapRunOptions.TireStart` (`TireStartConditions?`, défaut null) passé au `SimulationSetup` (l. ~93) ; `LapRunOptions.LoopCompleted` (`Action<int, VehicleRenderSnapshot>?`) appelé quand `driver.LoopsCompleted` augmente.
- MLTP et tour optimal : `TireStartConditions.Optimal(specs, 20f)`.
