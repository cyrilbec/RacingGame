# Prompt 14 — Contrôles : profils, périphériques, liaisons

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-entrees.md](contrat-entrees.md).

- Objectif et périmètre : `HostControls` (partie profils, périphériques, liaisons, catalogue d'actions) ; les écrans de commandes ne référencent plus `RacingGame.Controls`.
  - Tests d'abord : « frontière : équivalence entrées profils » : pour le profil par défaut et un profil modifié (liaison clavier, liaison périphérique simulé, mode de boîte), la séquence d'appels de la façade produit le même état de `ControlsService` (`ProfileStore`, `ActiveProfile`, liaisons) que la séquence directe, comparé champ à champ ; les DTO jumeaux (`DeviceView`, `ProfileView`, `BindingView`, `ActionView`, `TransmissionMode`) égalent les originaux (réflexion sur les noms et valeurs d'énumérations).
  - Écrire la façade comme une classe mince dans `RacingGame.Host` (`HostControls`, fichiers `HostControls.Profiles.cs`, `.Devices.cs`), obtenue par `GameHost.Controls` (type `HostControls`) ; aucune logique nouvelle, aucune copie de règle de `DrivingCommandMapper`.
  - Migrer `ControlsHost.cs` (relais vers `ControlsService`, ~97-103), `ControlsScreen*.cs` (7 fichiers, parties profils et liaisons), `RacingGameRoot.cs` (`Controls`, `ActiveProfile.Transmission`, `GearDiagnostic`).
  - Les membres exacts à couvrir sont ceux des « Acquis » du prompt 13 ; ne rien ajouter qui n'y soit pas.
- Fichiers de départ : `src/RacingGame.Client/Controls/ControlsHost.cs` (~97-103), `src/RacingGame.Client/ControlsUi/ControlsScreen*.cs` (7 fichiers, dont `ControlsScreen.Bindings.cs`, `.Capture.cs`, `.Devices.cs`, `.Preview.cs`), `src/RacingGame.Host/ControlsService.cs` (~55 membres publics, 454 lignes) et `ControlsService.Driving.cs`, `src/RacingGame.Host/GameHost.cs`. `ControlsService` est déjà dans `RacingGame.Host` mais sa surface publique expose des types de `Controls`, `ForceFeedback`, `Session` : `HostControls` la remplace et `ControlsService` passe `internal`.
- Cliquet : retirer les lignes `…|Controls` des fichiers migrés ; `ForceFeedbackPanel.cs` et la calibration restent pour le prompt 15.
- Scénarios d'itération : `RG_ONLY=frontière|host|commandes` ; fin de prompt : headless complet, build client.
- Critère de sortie : scénarios verts, empreinte inchangée, aucun verrou ajouté.
