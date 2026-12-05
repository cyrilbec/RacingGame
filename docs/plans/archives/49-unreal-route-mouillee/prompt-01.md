# Prompt 01 — API C version 3 : exports de l'état de route

Modèle : Sonnet, thinking medium.

Contrats à lire : [contrat-api.md](contrat-api.md).

- Objectif et périmètre : `RG_API_VERSION` 3, structures `rg_road_overlay_info` et `rg_skid_point`, trois exports et leur scénario, sections « En-tête », « Règles des exports » et « Scénario » du contrat. Pas de code Unreal.
- Fichiers de départ : `src/RacingGame.Host.Native/include/rg_host.h` (l.15, l.99-141), `src/RacingGame.Host.Native/Exports.cs` (`ApiVersionValue` l.12, `RoadFrame` l.244-261, `Resolve` l.~264), `NativeHost.cs` (`SessionInfo` l.77, `Dispose` l.91), `SessionInfoBlock.cs` (modèle de mémoire native), `src/RacingGame.Host/SessionInfo.cs` (l.27-51), `HostBuffers.cs` (l.6-53), `src/RacingGame.Physics.Headless/NativeHostScenarios.Api2.cs` (`VerifyRoadFrame` l.117-154, `RequireEighteenExports` l.157-170, constantes l.~427), `NativeHostScenarios.cs` (l.240), `Program.cs` (l.381), `tools/native/publish-host.ps1` (l.7-12). Documentation : `src/RacingGame.Host/README.md` (nombre d'exports), `docs/portage-moteur.md` (l.~195), `src/RacingGame.Physics.Headless/README.md` (l.11).
- Scénarios d'itération : `RG_ONLY="natif :"` ; fin de prompt : la même commande (pas de suite complète).
- Critère de sortie : tous les scénarios « natif : » verts, dont « natif : état de route » ; `tools/native/publish-host.ps1` réussit et publie la DLL.
