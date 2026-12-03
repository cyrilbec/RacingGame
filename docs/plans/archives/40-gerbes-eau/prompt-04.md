# Prompt 04 — Rendu Godot : étrave, jet, nuage de traîne

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-rendu-gerbe.md](contrat-rendu-gerbe.md).

- Prérequis : `src/RacingGame.Client/Vehicle/VehicleTireEmissions.cs` contient l'émetteur `TireSteam` (correctif de la vapeur fusionné). Sinon `Bloqué (prérequis : fusionner feature/vapeur-pluie dans main puis main dans la branche)`.
- Objectif : créer `SprayView` selon le contrat, l'alimenter chaque image depuis `FrameView`, retirer l'émetteur `TireSpray`, et retirer de `ReadElsewhere` (`FrontiereClientScenarios.cs`) les exceptions `plan 40 : lu au prompt 04`.
- Fichiers de départ : `src/RacingGame.Client/Gameplay/RainParticles.cs` (modèle de nœud piloté par l'image) ; `src/RacingGame.Client/RacingGameRoot.cs` (~160) et `RacingGameRoot.Presentation.cs` (~46) ; `src/RacingGame.Client/Vehicle/VehicleTireEmissions.cs` (`_puffMesh` ~71, `AttachWheel` ~135, `Emit` ~215, `EquippedWheels` ~128) ; `src/RacingGame.Client/Vehicle/VehicleView.Wheels.cs` ; `src/RacingGame.Client/OpponentVehicleView.cs` (~114) ; `tools/verify_tire_emissions.gd`.
- Ni masse ni physique dans le client : uniquement les règles d'émission et d'affichage du contrat.
- Aucune allocation par image (tableaux d'accumulateurs préalloués pour 32 voitures × 4 roues).
- Itération : `RG_ONLY="frontière|architecture"`, puis compilation du client (`dotnet build src/RacingGame.Client -c Debug`).
- Critère de sortie : headless complet vert ; client compilé. Validation Godot complète au prompt 06.
- Essai en jeu (à lister au compte rendu) : Porsche 992, Imola, forte pluie, 10 adversaires : vague d'étrave des roues avant, jet qui retombe, nuage derrière la voiture de devant, rien au-delà de 150 m.
