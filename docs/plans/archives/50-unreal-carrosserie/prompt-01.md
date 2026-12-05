# Prompt 01 — API C version 4 : visuel du véhicule

Modèle : Sonnet, thinking medium.

Contrats à lire : [contrat-api-v4.md](contrat-api-v4.md).

- Objectif et périmètre : `rg_vehicle_visual_info`, export `rg_host_vehicle_visual`, version 4, scénario « natif : visuel du véhicule ». Pas de code Unreal.
- Fichiers de départ : `src/RacingGame.Host.Native/include/rg_host.h`, `Exports.cs`, `SessionInfoBlock.cs` (modèle de bloc natif et de chaînes), `NativeHost.cs`, `src/RacingGame.Host/SessionInfo.cs` (l.118-161), `src/RacingGame.Host/VehicleConfigurationInfo.cs` (l.11-18), `src/RacingGame.Physics.Headless/NativeHostScenarios.Api2.cs` (contrôle des exports, constantes), `Program.cs`, `tools/native/publish-host.ps1`, `src/RacingGame.Host/README.md`, `docs/portage-moteur.md`.
- Scénarios d'itération : `RG_ONLY="natif :"` ; fin de prompt : la même commande.
- Critère de sortie : scénarios « natif : » verts ; `publish-host.ps1` réussit.
