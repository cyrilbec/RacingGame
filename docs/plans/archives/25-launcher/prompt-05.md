# Prompt 05 — Catalogue : voiture, vue, commandes, retour de force

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-options.md](contrat-options.md).

- Objectif et périmètre : groupes `car`, `view`, `controls`, `ffb` du tableau, et `GameHost.Options`.
  - `car.*`, `view.*` : par `VehicleSettingsSession` (`ControlsService.Cockpit` ~101), sur le véhicule de `session.vehicle` hors partie et celui de la session en partie. Écritures à créer dans `HostSettings` (`SetAbsLevel`, `SetTcLevel`, `SetBrakeBiasOffset`, `SetThrottleLevel`, `SetEngineMap`, champ de vision du capot s'il manque) : mêmes valeurs, même magasin et même annonce que `CockpitAdjustments.Adjust` (une seule logique, appelée par les deux chemins). Niveaux, cartes et bornes lus dans le `CockpitSpecs` du manifeste, en interne.
  - `controls.*`, `ffb.*` : sur le profil actif, par `SetGain`, `SetFeedbackProcessor`, `SetFeedbackSettings`, `SetForceFeedbackRate` et, pour les champs sans setter, par `ControlsService.Apply` d'un clone du profil. Les sauvegardes différées (0,25 s, `FlushGain` ~391-407) sont vidées par `Flush`.
  - Bornes littérales des écrans → `Options/OptionBounds.cs`, référencées par le catalogue et par `SetGain` ; le scénario `catalogue` les compare à `ForceFeedbackSettings.Validate`.
  - `GameHost.Options` : même catalogue, branché sur le `ControlsService` de la session ; `Set` d'une option `Immediate` agit aussitôt (contrat, « En partie »).
  - Les quatre actions de réglage au volant et `FfbTuner` : prompt 12.
- Fichiers de départ : `src/RacingGame.Host/Options/` (prompt 04), `HostSettings.cs` (~56-70, ~176-202), `ControlsService.cs` (~101-103, ~125-143, ~280-300, ~325-407), `GameHost.cs`, `src/RacingGame.Controls/VehicleSettings.cs` (~31-43), `VehicleSettingsSession.cs` (~96-153), `CockpitAdjustments.cs` (~34-65), `ControlProfile.cs` (~21-39, ~56-72), `src/RacingGame.Physics/Contracts/CockpitSpecs.cs`, `src/RacingGame.ForceFeedback/ForceFeedbackSettings.cs` (~25-59), `src/RacingGame.Client/ControlsUi/ControlsScreen.cs` (~246-325), `ControlsScreen.Feedback.cs` (~29-112), `Gameplay/ForceFeedbackPanel.cs` (~64-75).
- Scénarios : valeurs et seuils intouchables (attendu faux = `Bloqué (échec : …)`) ; mécanique corrigeable (règle commune).
- Scénarios d'itération : `RG_ONLY=options : catalogue|options : écriture|options : équivalence|options : application|frontière|architecture` ; fin de prompt : mêmes scénarios, build du client.
- Critère de sortie : ces scénarios verts ; empreinte inchangée ; 500 lignes par fichier.
