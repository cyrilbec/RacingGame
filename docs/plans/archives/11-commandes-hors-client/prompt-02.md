# Prompt 02 — Réglages du véhicule dans Controls

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-reglages-vehicule.md](contrat-reglages-vehicule.md).

- Résultat attendu : les règles des réglages d'aides et du siège (`CockpitAdjustments`) et la session des réglages par véhicule (`VehicleSettingsSession`) vivent dans `RacingGame.Controls` et sont testées en headless. Messages, valeurs stockées, événements et sauvegarde différée inchangés.
- Comportements touchés : touches ABS, TC, répartition, cartographies moteur et de pédale, siège, FOV, rétroviseurs, sauvegarde de `vehicle_settings` ; écran des commandes et tableau de bord qui annoncent ces réglages.
- Départ : `src/RacingGame.Client/Controls/CockpitCameraSettings.cs`. Déplacer selon le contrat (`git mv`, puis découpe), mettre à jour `ControlsHost`, `ControlsScreen` et `RacingGameRoot` (renommage du type seulement).
- `RacingGame.Controls.csproj` : ajouter la référence `RacingGame.Physics` (`CockpitSpecs`, `CockpitSelection`). Mettre à jour dans le même commit la ligne `Controls` de la table de `docs/ARCHITECTURE.md` et `ArchitectureScenarios.Graph`.
- Nouveau `src/RacingGame.Physics.Headless/CommandMappingScenarios.cs`, scénario « commandes hors client : réglages du véhicule » enregistré dans `Program.cs`. Cas :
  - ABS et TC : borne haute et basse, retour à `null` au niveau par défaut, « ABS coupé » au niveau 0 ;
  - répartition : pas répétés sans dérive (arrondi), bornes ;
  - cartographie moteur : bouclage dans les deux sens ;
  - réglage absent du véhicule : `Changed` faux et message « non réglable » ;
  - siège : pas, bornes, arrondi, reset ;
  - `Selection` borne les valeurs stockées ;
  - session sur un dossier temporaire : sauvegarde après `Tick` cumulés de 0,5 s, `Flush` au changement de `VehicleId`, relecture identique par `Load`.
- Docs : `src/RacingGame.Controls/README.md` (réglages par véhicule), `src/RacingGame.Client/controls.md` et `docs/ARCHITECTURE.md` (« Commandes de cockpit ») : remplacer `CockpitCameraSettings`.
- Validation : `$env:RG_ONLY="commandes hors client"` pendant l'itération ; à la fin, `dotnet build src/RacingGame.Client -c Debug`, puis `./tools/verify-quick.ps1 -HeadlessOnly`. Le contrôle Godot (`verify_dashboard_display.gd`) passe au prompt 03.
