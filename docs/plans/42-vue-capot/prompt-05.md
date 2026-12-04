# Prompt 05 — Marqueur, raccordement et application à la caméra

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-manifeste-capot.md](contrat-manifeste-capot.md), [contrat-camera-capot.md](contrat-camera-capot.md), [contrat-support-capot.md](contrat-support-capot.md).

- Objectif : la vue capot lit le marqueur `HoodCamera`, applique l'inclinaison et le FOV du manifeste, et tremble avec le support moyenné sur l'image.
- Fichiers de départ :
  - client : `src/RacingGame.Client/Vehicle/VehicleView.cs` (~l.110, ~l.243, ~l.266, ~l.297) et `src/RacingGame.Client/RacingGameRoot.cs` (~l.93, ~l.342) ;
  - hôte : `src/RacingGame.Host/HostOptions.cs` (~l.86), `src/RacingGame.Host/GameHost.Compose.cs` (~l.115) et `src/RacingGame.Host/GameHost.Tick.cs` (~l.126) ;
  - caméra : `src/RacingGame.Frontend/Camera/CameraRig.cs` (~l.35, ~l.175, ~l.192-196).
- Règle de frontière : le client ne fait que fournir la position (fournisseur) ; tout calcul a lieu dans l'hôte. Aucun nouveau champ dans `FrameView`.
- Sans bloc `visual.hoodCamera` : pose de la caméra identique au bit à aujourd'hui. Les scénarios `CameraRigScenarios` et `FrontiereCameraScenarios` doivent rester verts sans modification de leurs seuils.
- Scénarios à ajouter dans `CameraRigScenarios.cs` :
  - `HoodMountPitchRad = 0,01` → l'axe de visée (repère ISO, voiture à plat) descend de 0,01 rad de plus qu'à 0, à 1e-5 près ;
  - `HoodMountRollRad = 0,01` → l'axe droit de la caméra prend une composante Z négative de sin(0,01) à 1e-5 près ;
  - `HoodFovDegrees = 60` → FOV publié 60 ;
  - `HoodPitchDownDegrees = 10` → inclinaison de 10°.
- Étendre `FrontiereClientScenarios.cs` (~l.236) avec `HoodMountProvider`.
- Pas de test pendant le développement : ne lancer ni build, ni RG_ONLY, ni verify-quick, ni Godot. Le code est écrit par lecture du contrat ; l'utilisateur teste en fin de plan (prompt 10).
- Critère de sortie : scénarios verts. Acquis : noms des propriétés `CameraRig` ajoutées.
