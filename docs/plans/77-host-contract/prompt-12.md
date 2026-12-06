# Prompt 12 — Godot, lot 3 : véhicule, tableau de bord, pare-brise

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-regles.md](contrat-regles.md), [contrat-interfaces.md](contrat-interfaces.md), [contrat-inventaire.md](contrat-inventaire.md).

- Objectif : rebrancher sur le contrat `Vehicle/` (26 fichiers : `VehicleView*`, `VehicleDashboardLights`, `VehicleKeychain`, `VehicleDriverMotion`, `VehicleWindowNet`, `VehicleWiper`, `WindscreenRain`, `WindscreenDropRaster`, `VehicleTireDeformation`, ...) et ce qui reste de `RacingGame.Client.Godot` (`CoordinateConverter.cs`, `Main.tscn` non concerné).
- Remplacements : `new KeychainPendulumDynamics(...)`, `new DriverBodyDynamics(...)`, `new WindowNetDynamics(...)`, `new WindscreenDrops/Glass/Water(...)`, `new DashboardLightsEngine(...)`, `DashboardRehearsal`, `WiperRehearsal`, `CameraAnchorRules` par la création de `Services.Presentation` (interfaces du prompt 08), une fois par véhicule, jamais par image. Les méthodes de pas gardent leurs arguments (`in`/`ref`, `Span`) ; aucune lambda ni allocation par image.
- `HostTireGeometry`, `HostWeatherLook` et autres types de données : déjà dans le contrat ; changer seulement les `using` si l'inventaire a déplacé un espace de noms (normalement aucun).
- Les calculs restent côté hôte ; le client applique. Une formule recopiée dans le client est un `Bloqué (décision : <fichier>)`.
- Le csproj n'est pas modifié (prompt 13). Contrôle de lot comme au prompt 10, sur `Vehicle/` et la racine : 0 identifiant de type de l'hôte hors contrat dans tout le client.
- Aucun test Godot. Build : `dotnet build src/clients/RacingGame.Client.Godot/RacingGame.Client.Godot.csproj -c Debug --nologo -v q`.
- Scénarios d'itération : `RG_ONLY=frontière : accès directs|frontière : champs consommés|équivalence|contrat d'hôte : jetons|architecture`.
- Critère de sortie : build 0 erreur ; contrôle de lot à 0 sur tout le client ; scénarios verts ; commit.
