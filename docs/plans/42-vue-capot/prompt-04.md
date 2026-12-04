# Prompt 04 — Dynamique du support et pas de la session

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-support-capot.md](contrat-support-capot.md).

- Objectif : faire passer les scénarios du prompt 03 et publier le support à chaque pas physique.
- Fichiers de départ :
  - `src/RacingGame.Physics/Presentation/HoodMountDynamics.cs` (squelette) ;
  - `src/RacingGame.Host/Presentation/HoodMountSampler.cs` (squelette) ;
  - `src/RacingGame.Session/PhysicsSession.cs` (`ConfigureHoodMount`, `AdvanceWipers` ~l.428 comme modèle, appel ~l.356, remise à zéro ~l.276, publication ~l.395) ;
  - `src/RacingGame.Physics/Contracts/IVehicleSimulation.cs` (`VehiclePresentation`, ~l.51).
- Vérifier dans `VehicleState` le repère de `AngularVelocityRadPerSec` et l'écrire en commentaire.
- Ne pas modifier `HoodMountScenarios.cs` ni ses tolérances. Une valeur attendue fausse = `Bloqué (échec : …)` avec le calcul.
- Ajouter le second scénario du contrat (« vibreur d'Imola ») : reprendre `CabinVibrationScenarios.ImolaCurb` (appelé dans `Program.cs` ~l.216), avec le support par défaut et `r` = position capot heuristique de la voiture de référence (au moins 1,2 m devant et 0,4 m au-dessus de la référence). Exiger : crête de `pitch` dans [0,05° ; 2°] à 22 et 45 m/s, et `|roll|` non nul. Donner la crête et la valeur RMS dans le compte rendu.
- Étendre `RealtimeAllocationScenarios.cs` (~l.38) : session avec `ConfigureHoodMount`, aucune allocation.
- Pas de test pendant le développement : ne lancer ni build, ni RG_ONLY, ni verify-quick, ni Godot. Le code est écrit par lecture du contrat ; l'utilisateur teste en fin de plan (prompt 10).
- Critère de sortie : tous les scénarios du support verts. Acquis : crêtes au vibreur et repère de `AngularVelocityRadPerSec`.
