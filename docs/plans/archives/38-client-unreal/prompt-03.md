# Prompt 03 — Informations de session à plat

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-session-info.md](contrat-session-info.md), [contrat-api-c.md](contrat-api-c.md).

- Objectif : export `rg_host_session_info` et structs `rg_*_info` dans `rg_host.h`.
- Fichiers de départ :
  - `src/RacingGame.Host/SessionInfo.cs` (records `VehicleInfo` ~l.70, `VehicleVisualInfo`, `VisualNodesInfo`, `StageInfo` ~l.27, `SpawnInfo` ~l.115) ;
  - `src/RacingGame.Host.Native/Exports.cs`, `ExportErrors.cs`, `NativeHost.cs` (prompts 01-02) ;
  - `src/RacingGame.Physics.Headless/NativeHostScenarios.cs`.
- Construction : `SessionInfoBlock.Build(SessionInfo info)` calcule la taille totale (structs, puis chaînes UTF-8 terminées par 0, puis tableaux `float`), alloue un bloc (`NativeMemory.Alloc`), écrit et rend le pointeur. `NativeHost` le garde et le libère dans `Dispose`. `rg_host_session_info` avant `rg_host_create` réussi est impossible (poignée) ; appel répété → même pointeur.
- `rg_vehicle_info` : ne pas lire `StageInfo.OverlayMesh` (tâche asynchrone, hors contrat).
- Scénario « natif : informations de session » : Porsche 992 Cup sur Imola, `engine = 1` ; lecture par pointeurs du bloc rendu par l'export ; égalités du contrat (nombres au bit près, chaînes décodées) ; même pointeur au second appel ; nœuds de roue non nuls pour la Porsche (sinon : nommer le champ manquant et le laisser `NULL`, sans échec).
- Scénarios d'itération : `RG_ONLY="natif :|architecture"` ; fin de prompt : headless complet (`AGENTS.md`).
- Critère de sortie : scénario vert ; `rg_host.h` déclare les structs et l'export ; `sizeof` des structs miroirs C# = taille attendue en C (`static_assert` dans `rg_host.h`, valeurs relevées par le scénario et recopiées).
- Acquis à proposer : noms C# des nœuds de roue, de frein et du volant retenus ; tailles `rg_vehicle_info`, `rg_session_info`.
