# Prompt 10 — Commandes dans l'hôte : périphériques, profils, liaisons

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-controles.md](contrat-controles.md).

- Objectif et périmètre : `HostControls` sans la capture (prompt 11) ni le test d'effet (prompt 12) : sections « Règles », « Surface » (périphériques, profils, actions et liaisons, aperçu) et « Périphériques simulés » du contrat.
  - `HostUserData.Controls` rend l'objet, sur le `ControlsService` interne de `HostUserData` ; `HostUserData.Update` appelle sa mise à jour (échantillons, suspension).
  - Édition immédiate : chaque écriture clone le profil actif, `ProfileValidation.Validate`, puis `ControlsService.Apply` ; refus → `Rejected`, `Messages` rempli, rien n'est écrit. Lecture seule → `ReadOnly`.
  - Suspension : `UserDataLock.IsAnyHeld()` → périphériques DirectInput relâchés, rouverts ensuite.
  - `HostOptions.SimulatedControls` et `GameHost.SimulatedControls` ; `Client/Controls/ControlsSimulation.cs` reste tel quel jusqu'au prompt 21.
  - L'écran Godot reste en place jusqu'au prompt 21 ; aucune règle dupliquée : ce qui passe dans `Host` est appelé par `HostControls`.
  - Aucune allocation dans `Update` hors changement d'état.
- Fichiers de départ : `src/RacingGame.Host/Controls/` (surface du prompt 02), `Session/HostUserData.cs`, `ControlsService.cs` (~102-123, ~180, ~280-300, ~369-377), `ControlsService.Driving.cs` (~11-25), `src/RacingGame.Client/ControlsUi/ControlsScreen.cs` (~326-347, ~416-506), `ControlsScreen.Bindings.cs` (~26-205), `ControlsScreen.Devices.cs`, `ControlsScreen.Preview.cs`, `Controls/ControlsSimulation.cs` (~11-44), `src/RacingGame.Controls/` (`ControlDevices.cs` ~7-99, `ControlProfile.cs`, `ProfileValidation.cs` ~83-116, `ProfileStore.cs`, `ControlCatalog.cs`, `BindingResolver.cs`).
- Scénarios : valeurs et seuils intouchables (attendu faux = `Bloqué (échec : …)`) ; mécanique corrigeable (règle commune).
- Scénarios d'itération : `RG_ONLY=contrôles : profils|contrôles : équivalence|contrôles : suspension|frontière|architecture` ; fin de prompt : mêmes scénarios, build du client.
- Critère de sortie : ces scénarios verts ; 500 lignes par fichier.
