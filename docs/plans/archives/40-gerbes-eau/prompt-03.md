# Prompt 03 — Publication de la gerbe (adversaires, hôte, FrameView)

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-frontiere-gerbe.md](contrat-frontiere-gerbe.md).

- Objectif : publier débits et profondeurs d'eau des adversaires, faire tourner `SprayPlume` dans l'hôte via `SprayPublisher`, et écrire les nouveaux champs de `FrameView`.
- Fichiers de départ : `src/RacingGame.Physics/Contracts/IVehicleStepSource.cs` (`VehicleStepResult` ~26) ; `src/RacingGame.Physics/VehicleSimulator.Contract.cs` (`Advance`) et `VehicleSimulator.cs` (~408, profondeur publiée) ; `src/RacingGame.Session/OpponentState.cs` ; `src/RacingGame.Host/OpponentPublisher.cs` (modèle de publisher) ; `src/RacingGame.Host/GameHost.Tick.cs` (~91 `Reset`, ~112 `Fill`) ; `src/RacingGame.Host/FrameView.cs` (`OpponentView` ~100, `MaxOpponents` ~112, `CurrentVersion`) ; `src/RacingGame.Host/SessionInfo.cs` (`VehicleDynamicsInfo` ~74) ; `src/RacingGame.Client/Vehicle/VehicleView.Wheels.cs` (signe de l'axe arrière) ; `src/RacingGame.Physics.Headless/FrontiereClientScenarios.cs` (`ZeroAllowed`, `ReadElsewhere`) ; procédure `src/RacingGame.Host/README.md`, « Ajouter un champ à FrameView ».
- Scénario à créer dans `src/RacingGame.Physics.Headless/SprayPlumeScenarios.cs` (méthode nouvelle ; ne pas modifier les quatre scénarios du prompt 01) : « gerbe : publication des adversaires » du contrat. Pour la session avec adversaire, s'inspirer de `AdversairesScenarios.cs` (~51, ~157).
- Régénérer l'en-tête natif (`--write-native-header`) et le versionner.
- L'empreinte du solveur ne doit pas changer : si « empreinte » échoue, `Bloqué (échec : …)`, sans `--update-fingerprints`.
- Itération : `RG_ONLY="gerbe :|frontière|empreinte|natif|architecture"`.
- Critère de sortie : ces scénarios verts ; headless complet vert.
