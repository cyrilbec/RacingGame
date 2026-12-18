# Contrat d'un client (API C)

Ce qu'un moteur lit et appelle pour dessiner et piloter le jeu par l'API C seule (`src/RacingGame.Host.Native/include/rg_host.h`, `rg_frame_view.h`, `rg_keys.h`). Description de l'état actuel ; la frontière côté C# est dans [ARCHITECTURE.md](ARCHITECTURE.md#frontière-client), le portage Unreal dans [portage-moteur.md](portage-moteur.md).

## Exports et ordre d'appel

1. `rg_api_version` et `rg_frame_view_size` : comparés à l'en-tête compilé ; un écart interdit de continuer.
2. `rg_host_create(rg_host_options*, rg_host**)` : `struct_size`, `content_root` obligatoire, `user_data_dir`, `engine`, rappel `is_key_down`, rappel `log`, session par `session_path` (requête JSON) ou par `vehicle_id` et `stage_id`, rejeu par `replay_path`, `offline_step` et `replay_cameras` pour un rejeu pas à pas. `rg_session_resolve` résout véhicule et spéciale sans hôte.
3. Entre création et `rg_host_start` : `rg_host_set_wiper_geometry`, `rg_host_set_windscreen` (mesures sur le modèle du moteur) ; `rg_host_set_anchors`, `rg_host_set_body_bounds`, `rg_host_set_tire_points` tant que le modèle change (`view.body_anchors` rend les ancres capot et arrière).
4. `rg_host_start`, puis `rg_host_tick(h, real_dt, view)` à chaque image ; après chaque tick : lire la vue, `rg_host_next_event` jusqu'à 0, `rg_host_skid_points`, `rg_host_road_overlay` (jusqu'à `ready` = 1), `rg_host_copy_road_texture`, `rg_host_windscreen_water`.
5. `rg_host_session_info` et `rg_host_vehicle_visual` une fois après le démarrage (pointeurs valables jusqu'à `rg_host_destroy`).
6. Commandes à la demande : `rg_host_notify_key`, `rg_host_set_focused`, `rg_host_send_action`, `rg_host_notify_pointer` ; lectures de réglages : `rg_host_render_quality`, `rg_host_render_effects`, `rg_host_display_mode`, `rg_host_render_setting_effective` (valeur décidée par l'hôte pour un réglage fin : choix enregistré, sinon préréglage ; `-1` si l'hôte ne décide pas, `-2` en erreur).
7. `rg_host_destroy`. Un code négatif est une erreur ; `rg_last_error` donne le texte (thread appelant).

Un appel est valide depuis un seul thread, celui du moteur. Les exports `rg_host_copy_ffb_telemetry` et `rg_diag_solver_hash` servent au retour de force et au diagnostic, pas au dessin.

## Vues et fréquence

- `rg_frame_view` (rempli par `rg_host_tick`, `version` = `RG_FRAME_VIEW_VERSION`) : tout ce qui varie par image : caisse, roues, pneus, tableau, dégâts, balais, caméra, météo, rejeu, entrées, adversaires (31 au plus), projections, `hud`, `dash_screen`, `effects`, `view`. Les structures sont à alignement de 4 octets. Version 16 : `weather.look` ne porte que des facteurs sans unité (`sun_factor`, `ambient_energy_factor`, `background_factor`, `ambient_color_weight`, `cloud_weight`, densité de brouillard, réglage de saturation, humidité hors piste), appliqués par le moteur à la base sèche relevée sur ses propres composants au démarrage (couleurs et part du ciel : `RG_CLOUD_*`) ; plus d'export de base sèche. `telemetry_panel_visible` dit si le panneau de télémétrie est ouvert : l'hôte le tient (touche de télémétrie seule) et le moteur le montre si et seulement s'il vaut 1 ; plus d'export `rg_host_set_telemetry_visible`.
- Groupe motopropulseur (plan 112, version 25) : `powertrain` (`rg_powertrain_view`, en fin de `rg_frame_view`) porte le quota de push-to-pass restant (s), son état actif et son délai de réactivation (s), l'énergie hybride (kJ et fraction 0 à 1) et la puissance du moteur électrique (kW, signée). `push_to_pass_present` et `hybrid_present` à 0 : bloc absent, valeurs à 0. Les clients lisent ces sorties sans retour sur le solveur (HUD de Godot : ligne « P2P / CHARGE »). Les signaux du tableau de bord (29) ne changent pas : leur ajout déplacerait toute la vue et la structure de répétition de 256 octets, il est reporté.
- Planning de rafraîchissement (plan 128, version 26) : `render_schedule` (`rg_render_schedule_view`, en fin de `rg_frame_view`) porte `frame` (images publiées, 0 à la première), `mirrors_due` (rétroviseurs redessinables cette image, d'après `MirrorCadence`) et `probe_due` (cube de reflet de la carrosserie, propre à Godot, d'après `GodotBodyReflectionRefresh`). Le client lit, ne compte pas les images. Constante `RG_SMALL_SCENERY_METERS` (10 m) : plus long côté d'un petit décor.
- Oiseaux (plan 64) : `view.bird_count` (`FrameView.BirdCount`) donne le nombre d'instances de la dernière image ; `rg_host_birds(h, dst, capacity)` copie les `rg_bird` (repère du moteur, capacité 256), appelé après chaque tick. Descriptions : objet `birds` du JSON de description de scène (espèces, modèles, rig) ; aucun client n'ouvre `wildlife.json`. Option « Oiseaux » (None, Few, Normal) : aucun coût ni nœud quand elle vaut None.
- Tampons de l'hôte : traces de pneus (`rg_skid_point`, vidées à chaque tick), superposition de route (`rg_road_overlay_info`, maillage et textures de gomme et d'eau, champs d'herbe et d'ornières), eau du pare-brise (`rg_windscreen_water`), repère de route (`rg_host_road_frame`).
- `rg_session_info` : véhicule et adversaires (noeuds de roue, volant, apparition, rayons, voies), spéciale (longueur, départ, arrivée, points de passage), `ffb_status_labels` (libellés de `rg_ffb_sample.status`, un par ligne, à lire seulement si `struct_size` le couvre), `last_replay_path` (chemin de la copie du dernier essai enregistré, écrite à l'arrêt de l'hôte ; un essai de 30 s simulées au moins est enregistré ; à lire seulement si `struct_size` le couvre). `rg_vehicle_visual_info` (joueur = 0, adversaires = 1 à n) : noeuds du modèle, habitacle, limites des écrans de bord, géométrie de pose, `livery_id` (livrée choisie, vide sans livrées ; API 28, à lire seulement si `struct_size` le couvre). Le catalogue de livrées (matériau remplacé, identifiants) est dans le bloc `liveries` de `rg_content_describe_vehicle` ; le client importe une texture par livrée et remplace la texture de base du matériau désigné.
- Un champ ajouté l'est en fin de structure ; la lecture d'une structure à taille variable teste `struct_size`.

## Descriptions de scène

`rg_content_describe_stage` et `rg_content_describe_vehicle` rendent du JSON UTF-8 sans BOM (version 1), sans hôte ni verrou ; la mémoire se libère par `rg_content_free`. La spéciale décrit familles de surface, aspect de rendu, passages couverts, herbe, plantes, bords de piste, rubans, listes de matériaux. La spéciale décrit aussi les constantes de placement de l'herbe et l'ordre des points d'un pavé (`grass.pointOrder` ; tirages en jeu : `rg_host_grass_chunk`), les variantes des zones d'herbe (`grass.zoneVariants`, `[quarts de tour, lacet, décalage de tirage]` du pavé (x, z) à l'indice `(z mod n) * n + (x mod n)`, modulo positif, n = racine du nombre d'entrées (16) : un client qui génère l'herbe dans son shader pose le pavé (0, 0) comme motif commun et n'appelle `rg_host_grass_chunk` qu'une fois), les entrées multicouches de `materials.json` (`multilayerMaterials`), les matériaux de route et de vibreur (`roadMaterials`) la texture de feuillage par essence (`speciesFoliage`), les autres clés de `species.json` (`speciesLooks`), la scène visuelle (`visualModel`) et le modèle de chaque objet de bord de piste (`tracksideModels` : fichier, distances de niveau) : un script d'import n'ouvre aucun de ces fichiers. Le véhicule décrit oeil du pilote, pivot du volant, noeuds de roue, groupes, rôles de peinture, dimensions, noeuds placés, modèle glTF (`visualModel`) et pièces de l'habitacle (`cabinNodes`). Les constantes de placement (cellule des rubans, texels et fenêtre des champs de sol et des bas-côtés) sont des `#define RG_*` de `rg_host.h`, comparés au contrat par « natif : constantes ». La description de scène porte aussi `wallGround` (grille d'altitude de la chaussée, plan « sol-tampons », altitudes en base64 float32 petit-boutiste), calculée par le cœur (`WallGroundGrid`) : aucun client ne la recalcule. Positions en mètres, axes ISO sauf mention contraire dans le JSON.

## Requête de session

Fichier JSON passé par `session_path` : véhicule, spéciale, rejeu éventuel et `Conditions` (météo, adversaires). Sans fichier, `vehicle_id` et `stage_id` donnent une partie par défaut.

## Commandes et événements

- Touches : rappel `is_key_down(code, user)` (codes `RG_KEY_*`) lu par l'hôte à chaque pas ; `rg_host_notify_key` pour un appui isolé.
- Événements (`rg_host_event`) : `RG_EVENT_ACTION`, `RG_EVENT_NOTICE`, `RG_EVENT_COCKPIT`, `RG_EVENT_SIMULATION_FAULT`, `RG_EVENT_QUIT_REQUESTED` ; la file se vide à chaque image.
- Pause et reprise : `pause_state` et `resume_countdown` de la vue.

## Ce qui reste au moteur

Chargement et pose des modèles (maillages, ancrages, balais, pare-brise : mesurés sur le modèle puis déclarés à l'hôte), shaders et matériaux, rendu, fenêtre et focus. L'audio FMOD, les entrées matériel (volant, DirectInput) et le retour de force sont tenus par l'hôte ; le moteur ne fournit que les DLL FMOD voisines.

## Ajouter un moteur

`HostEngine` (contrat) est une énumération fermée : Godot, Unreal, Unity. Un moteur qui réutilise le repère, l'unité et les touches d'un moteur existant choisit sa valeur et ne touche pas l'hôte. Un nouveau repère demande un membre de `HostEngine`, un préréglage dans `EngineAxes` (`RacingGame.Frontend`), une branche de `HostContent.Coordinates`, la liste de repli de `HostPaths` (un dossier utilisateur par moteur) et le moteur par défaut de `NativeHostOptions`. Les constantes de présentation (`PresentationConstants`) sont lues dans `rg_host.h` (`RG_*`). Un identifiant ouvert fourni par le client toucherait la centaine d'usages de `HostEngine` (launcher, réglages, dossiers) : non fait, à planifier si un quatrième moteur arrive.

## Preuve

Le client de référence (`tools/reference_client/`, Python et ctypes, construit des seuls en-têtes) joue Imola, une partie sous la pluie et un rejeu, sans fichier du jeu ni règle. Lancement : `./tools/reference_client/run.ps1` ; rapport `artifacts/reference-client/rapport.json` ; tests « client de référence : » de `tests/RacingGame.EndToEnd.Tests`. Les besoins d'un moteur sont dans `tools/reference_client/besoins.json`.
