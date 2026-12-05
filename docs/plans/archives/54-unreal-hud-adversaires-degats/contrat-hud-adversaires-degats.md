# Contrat — HUD, adversaires, dégâts

## HUD (`ARacingHud`)

Portage de `MinimalHud.cs` et `MinimalHud.Fault.cs` en dessin Canvas (`ARacingHud::DrawHUD`) : mêmes éléments, mêmes positions relatives (fractions de l'écran), mêmes formats de nombre et mêmes couleurs ; polices du moteur (`GEngine->GetLargeFont()` et `GetMediumFont()`), mise à l'échelle par la hauteur de l'écran (référence 1 080 px). Masqué en mode capture. Les données viennent de `rg_frame_view` (champs lus par `MinimalHud.cs`, via leurs miroirs C).

## Adversaires

- Import : `import-content.ps1` accepte plusieurs `-Vehicle` ; chaque modèle a son `nodes.json` (même règle que le joueur).
- `ARacingOpponentPawn` (pas de caméra, pas d'entrée) : un par adversaire, créé par `ARacingGameMode` après `StartHost` à partir de `rg_session_info.opponents[i]`. Pose à chaque image : `opponents.items[i].body` ; roues : rotation `spin_rad`, braquage `steer_rad` (avant), suspension `suspension_meters`, comme `OpponentVehicleView.cs`. Matériaux : ceux du plan 50 si présents. Modèle non importé : message de statut, pas d'arrêt.
- Capture : forçage `opponents` (nombre) dans la tâche, transmis à la requête de session (`opponents` de `SessionRequest`, format de `src/RacingGame.Host/SessionRequest.cs`).

## Dégâts

- Import (`import_content.py`) : un nœud dont le maillage glTF porte des cibles `dmg_<zone>` est importé en maillage squelettique (un os, cibles de morphing conservées) ; journal `RG_IMPORT degats noeud=<n> cibles=<liste>`. Les autres nœuds restent statiques. `nodes.json` indique le type de chaque nœud (`"kind": "static" | "skeletal"`).
- Exécution (`URacingCarDamage`, composant de `ARacingCarPawn` et de `ARacingOpponentPawn` si l'hôte publie leurs dégâts ; sinon joueur seul) : pour chaque zone `z`, `SetMorphTarget("dmg_" + damage_zone_names[z], zone_weight01[z])` ; nœuds `dmg_splitter` et `dmg_wing` cachés quand `splitter_detached` ou `wing_detached` vaut 1 (règles de `VehicleDamageVisualizer.cs` l.37-38).
- Capture : forçage `damage` (poids imposé à toutes les zones, 0-1) et `detach` (1 = lame et aileron détachés).
