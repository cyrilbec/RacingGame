# Prompt 02 — Bloc de manifeste visual.hoodCamera

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-manifeste-capot.md](contrat-manifeste-capot.md).

- Objectif : déclarer, charger et valider le bloc `visual.hoodCamera` ; aucune utilisation en jeu à ce stade.
- Fichiers de départ :
  - `src/RacingGame.Physics/Configuration/VehiclePackageDefinition.cs` (`VehicleVisualNodes` ~l.252-277, `VehicleVisualInfo`) ;
  - `src/RacingGame.Client/Vehicle/VehiclePackageLoader.cs` (lecture de `visual` ~l.29) ;
  - `src/RacingGame.Client/vehicles/vehicle.schema.json` (bloc `visual`) ;
  - `src/RacingGame.Client/vehicles/README.md` (section du bloc `visual` et section 2 « marqueurs » ; ajouter `HoodCamera` à la liste l.9) ;
  - créer `src/RacingGame.Physics/Presentation/HoodMountDynamics.cs`, qui ne contient que `HoodMountSettings`.
- Ne rien ajouter aux trois `vehicle.json` (prompt 07).
- Scénarios : dans `src/RacingGame.Physics.Headless/VehicleContractScenarios.cs`, un cas qui charge un manifeste avec le bloc complet (valeurs du contrat relues) et un cas hors bornes (`pitchHz: 200` → `InvalidDataException`). Les scénarios qui chargent les trois voitures doivent rester verts.
- Pas de test pendant le développement : ne lancer ni build, ni RG_ONLY, ni verify-quick, ni Godot. Le code est écrit par lecture du contrat ; l'utilisateur teste en fin de plan (prompt 10).
- Critère de sortie : bloc chargé, validé et documenté (tableau du contrat dans le README).
