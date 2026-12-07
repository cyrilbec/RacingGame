# Prompt 02 — Scénario « couverture du contrat »

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-registre-clients.md](contrat-registre-clients.md).

- Objectif : ajouter « frontière : couverture du contrat (<client>) » pour chaque client du registre (`UsesEntryPoint`, `SetsSessionOption`) avec les catégories fermées du contrat, dans `src/RacingGame.Physics.Headless/FrontiereCouvertureScenarios.cs` (nouveau), enregistré dans `Program.cs` près des autres « frontière : ».
- Exports : liste lue dans `src/RacingGame.Host.Native/include/rg_host.h` (déclarations `rg_*(`). Lien export → membres : réflexion sur `[NativeExport]` (`src/RacingGame.Host.Contract/NativeExportAttribute.cs`, propriété `EntryPoint`).
- Remplir `EquivalentDonnees` pour les exports sans membre d'interface (`rg_host_road_frame`, `rg_host_road_overlay`, `rg_host_set_wiper_geometry`, `rg_host_vehicle_visual`) avec le symbole du contrat que Godot lit à leur place (`StageInfo.RoadFrameAt`, `HostCallbacks.WiperGeometry`…).
- Dérogations de départ, toutes au format `"plan 84, prompt NN"` :
  - Unreal → 03 : `set_weather_base`, `set_telemetry_visible` ;
  - Unreal → 04 : `set_viewer` ;
  - Unreal → 05 : `set_free_camera`, `free_camera_dragging` ;
  - Unreal → 09 : `adjust_cockpit`, `adjust_seat`, `duplicate_profile`, `set_simulated_*` ;
  - Unreal → 10 : `present_free`, `ground_height`, `force_tire_shape`, `settle_soft_parts`, `rehearse_*`, `paint_rubber_fixture`, `publish_water_fixture`, `set_rain_override` ;
  - Unreal : `replay_command` → 05 si Unreal n'a pas de commande de rejeu, sinon aucune entrée ;
  - Godot → 07 : option `OfflineStep`.
  Tout autre écart trouvé : le signaler dans le compte rendu et l'inscrire avec le prompt le plus proche par thème.
- Scénarios d'itération : `RG_ONLY=frontière : couverture du contrat`.
- Critère de sortie : le scénario passe avec ces tables, échoue si on retire une dérogation (essai manuel, puis remise) ; libellé ajouté à `docs/ARCHITECTURE.md`, « Frontière client » (une puce).
