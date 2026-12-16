extends SceneTree

# Verifie les objets de bord de piste d'un circuit (Sebring par defaut, --stage <id> pour un autre) : TracksideField present,
# autant d'instances que trackside.json et dressing.json (habillage) ensemble, aucun objet d'habillage a moins de 4 m du bord de piste, chaque objet a son fichier dans la bibliotheque, aucun noeud MultiMesh sans maillage.
# Affiche TRACKSIDE instances=<n> noeuds=<m>.

const Verify := preload("../../tools/godot/verify_vehicle.gd")

const DEFAULT_STAGE := "sebring"
# Demi-largeur de piste (road_frames.json) et marge exigee entre le bord et un objet d'habillage (contrat-bord.md).
const ROAD_HALF_WIDTH := 12.0
const DRESSING_EDGE_MARGIN := 4.0

func _initialize() -> void:
	call_deferred("verify")

func verify() -> void:
	var args := OS.get_cmdline_user_args()
	var stage_id := DEFAULT_STAGE
	if args.size() == 4 and args[2] == "--stage":
		stage_id = args[3]
		args = args.slice(0, 2)
	var user_data := Verify.user_data_dir()
	if DisplayServer.get_name() != "headless" or args.size() != 2 or args[0] != "--trackside" \
			or user_data != args[1].replace("\\", "/").simplify_path() or not user_data.contains("/trackside/"):
		fail("Attendu : --headless --script verify_trackside.gd -- --trackside dossier_userdata_isolÃ© [--stage identifiant]")
		return
	var data = JSON.parse_string(FileAccess.get_file_as_string("res://stages/%s/trackside.json" % stage_id))
	var library = JSON.parse_string(FileAccess.get_file_as_string("res://trackside/assets.json"))
	if typeof(data) != TYPE_DICTIONARY or typeof(library) != TYPE_DICTIONARY:
		fail("trackside.json ou res://trackside/assets.json est illisible.")
		return
	var dressing: Array = []
	var dressing_path := "res://stages/%s/dressing.json" % stage_id
	if FileAccess.file_exists(dressing_path):
		var dressing_data = JSON.parse_string(FileAccess.get_file_as_string(dressing_path))
		if typeof(dressing_data) != TYPE_DICTIONARY or typeof(dressing_data.get("instances")) != TYPE_ARRAY:
			fail("dressing.json est illisible.")
			return
		dressing = dressing_data["instances"]
	# Tours lointaines (horizon.json) : memes regles que l'habillage (comptees avec lui).
	var horizon_path := "res://stages/%s/horizon.json" % stage_id
	if FileAccess.file_exists(horizon_path):
		var horizon_data = JSON.parse_string(FileAccess.get_file_as_string(horizon_path))
		if typeof(horizon_data) != TYPE_DICTIONARY or typeof(horizon_data.get("instances")) != TYPE_ARRAY:
			fail("horizon.json est illisible.")
			return
		dressing = dressing + (horizon_data["instances"] as Array)
	# Pied de mur (wallfoot.json, plan 94) : instances wf_* ajoutees au champ, comptees mais hors regle de distance de l'habillage.
	var wallfoot: Array = []
	var wallfoot_path := "res://stages/%s/wallfoot.json" % stage_id
	if FileAccess.file_exists(wallfoot_path):
		var wallfoot_data = JSON.parse_string(FileAccess.get_file_as_string(wallfoot_path))
		if typeof(wallfoot_data) != TYPE_DICTIONARY or typeof(wallfoot_data.get("instances")) != TYPE_ARRAY:
			fail("wallfoot.json est illisible.")
			return
		wallfoot = wallfoot_data["instances"]
	var files := {}
	for asset in library["assets"]:
		files[asset["id"]] = asset["file"]
	for instance in (data["instances"] as Array) + dressing + wallfoot:
		if not files.has(instance["asset"]):
			fail("Objet %s absent de assets.json." % instance["asset"])
			return
	for id in files:
		if not FileAccess.file_exists("res://trackside/%s" % files[id]):
			fail("Fichier absent : res://trackside/%s." % files[id])
			return
	var error := Verify.start(root, {"session.stage": stage_id})
	if error != "":
		fail(error)
		return
	for i in 12:
		await process_frame
	var game := current_scene
	if game == null:
		fail("%s ne dÃ©marre pas." % stage_id)
		return
	var field := game.find_child("TracksideField", true, false)
	if field == null:
		fail("TracksideField absent du dÃ©cor de %s." % stage_id)
		return
	var stats: Dictionary = field.call("Stats")
	var expected: int = (data["instances"] as Array).size() + dressing.size() + wallfoot.size()
	print("TRACKSIDE instances=%d noeuds=%d" % [stats["instances"], stats["noeuds"]])
	if stats["instances"] != expected:
		fail("instances=%d, trackside.json, dressing.json et wallfoot.json en comptent %d." % [stats["instances"], expected])
		return
	var total := 0
	for node in field.get_children():
		if node is MultiMeshInstance3D:
			var multimesh: MultiMesh = node.multimesh
			if multimesh == null or multimesh.mesh == null:
				fail("Noeud %s sans maillage." % node.name)
				return
			if node.name.ends_with("_LOD0") or node.name.begins_with("DynamicTyres_"):
				total += multimesh.instance_count
		elif node is MeshInstance3D and node.mesh != null and node.name.begins_with("Trackside_"):
			total += 1
	if total != expected:
		fail("Les nœuds LOD0 et objets détachés portent %d instances, les fichiers de placements en comptent %d." % [total, expected])
		return
	var error_pile := check_piles(field, data["instances"], stage_id)
	if error_pile != "":
		fail(error_pile)
		return
	var error_dressing := check_dressing(stage_id, dressing)
	if error_dressing != "":
		fail(error_dressing)
		return
	var error_lod := check_lod_meters(field, library["assets"], (data["instances"] as Array) + dressing)
	if error_lod != "":
		fail(error_lod)
		return
	print("TRACKSIDE colonnes=%d pneusPile=%d" % [stats["colonnes"], stats["pneusPile"]])
	print("PASS  Objets de bord de piste : %d instances, %d noeuds MultiMesh." % [expected, stats["noeuds"]])
	quit(0)

# Chaque pneu de pile (au moins 2 pneus a 0,15 m en x, z) doit etre couvert par une colonne tyre_stack (x, z a 0,15 m, y dans la hauteur).
func check_piles(field: Node, instances: Array, stage_id: String) -> String:
	var columns: Array = field.call("Columns")
	var tyres: Array = []
	var grid := {}
	var dynamic_indices := {}
	var physics_path := "res://stages/%s/trackside_physics.json" % stage_id
	if FileAccess.file_exists(physics_path):
		var physics = JSON.parse_string(FileAccess.get_file_as_string(physics_path))
		if typeof(physics) == TYPE_DICTIONARY:
			for object in physics.get("objects", []):
				for visual in object.get("visuals", []):
					if visual.get("file", "") != "trackside.json" or visual.get("mode", "") != "replace":
						continue
					for range in visual.get("indices", []):
						for index in range(range[0], range[0] + range[1]):
							dynamic_indices[index] = true
	for index in instances.size():
		var item: Dictionary = instances[index]
		if dynamic_indices.has(index):
			continue
		if item["asset"] == "tyre":
			var key := Vector2i(floori(item["x"] / 0.15), floori(item["z"] / 0.15))
			if not grid.has(key):
				grid[key] = []
			grid[key].append(tyres.size())
			tyres.append(item)
	var piles := 0
	for item in tyres:
		var gx := floori(item["x"] / 0.15)
		var gz := floori(item["z"] / 0.15)
		var neighbours := 0
		for dx in range(-1, 2):
			for dz in range(-1, 2):
				for j in grid.get(Vector2i(gx + dx, gz + dz), []):
					if absf(tyres[j]["x"] - item["x"]) <= 0.15 and absf(tyres[j]["z"] - item["z"]) <= 0.15:
						neighbours += 1
		if neighbours < 2:
			continue
		piles += 1
		var covered := false
		for column in columns:
			var c: Vector4 = column
			if absf(c.x - item["x"]) <= 0.3 and absf(c.y - item["z"]) <= 0.3 and item["y"] >= c.z - 0.01 and item["y"] <= c.z + c.w + 0.01:
				covered = true
				break
		if not covered:
			return "Pneu de pile (%.2f, %.2f) sans colonne tyre_stack." % [item["x"], item["z"]]
	print("TRACKSIDE piles : %d pneus couverts par %d colonnes" % [piles, columns.size()])
	return ""

# Habillage (dressing.json) : aucun objet a moins de 4 m du bord de piste (distance plane a l'axe de route.json, demi-largeur 12 m).
# route.json : repere ISO (x, y) ; Godot (x, z) -> ISO (-z, -x).
func check_dressing(stage_id: String, dressing: Array) -> String:
	if dressing.is_empty():
		return ""
	var route = JSON.parse_string(FileAccess.get_file_as_string("res://stages/%s/route.json" % stage_id))
	if typeof(route) != TYPE_DICTIONARY:
		return "route.json est illisible."
	var points := PackedVector2Array()
	for frame in route["frames"]:
		points.append(Vector2(frame["center"]["x"], frame["center"]["y"]))
	var closest := INF
	var worst := ""
	for item in dressing:
		var p := Vector2(-float(item["z"]), -float(item["x"]))
		var best := INF
		for i in range(points.size() - 1):
			var d := p.distance_to(Geometry2D.get_closest_point_to_segment(p, points[i], points[i + 1]))
			if d < best:
				best = d
		if best < closest:
			closest = best
			worst = "%s (%.2f, %.2f)" % [item["asset"], item["x"], item["z"]]
	var limit := ROAD_HALF_WIDTH + DRESSING_EDGE_MARGIN
	print("TRACKSIDE habillage : %d objets, distance minimale a l'axe %.2f m (limite %.1f m)" % [dressing.size(), closest, limit])
	if closest < limit:
		return "Objet d'habillage %s a %.2f m de l'axe, moins que %.1f m (bord + 4 m)." % [worst, closest, limit]
	return ""

# Objet avec lodMeters dans assets.json (hotel_t7) : ses noeuds LOD1 et LOD2 commencent aux distances annoncees (fin du LOD0, fin du LOD1).
func check_lod_meters(field: Node, assets: Array, instances: Array) -> String:
	for asset in assets:
		if not asset.has("lodMeters"):
			continue
		var used := false
		for item in instances:
			if item["asset"] == asset["id"]:
				used = true
				break
		if not used:
			continue
		var lod: Array = asset["lodMeters"]
		var seen := 0
		for node in field.get_children():
			if not (node is MultiMeshInstance3D) or not node.name.begins_with(str(asset["id"]) + "_"):
				continue
			var expected := -1.0
			if node.name.ends_with("_LOD1"):
				expected = float(lod[0])
			elif node.name.ends_with("_LOD2"):
				expected = float(lod[1])
			elif node.name.ends_with("_LOD0") and not is_equal_approx(node.visibility_range_end, float(lod[0])):
				return "%s : fin du LOD0 %.1f m, lodMeters annonce %.1f m." % [node.name, node.visibility_range_end, float(lod[0])]
			if expected >= 0.0:
				seen += 1
				if not is_equal_approx(node.visibility_range_begin, expected):
					return "%s : debut %.1f m, lodMeters annonce %.1f m." % [node.name, node.visibility_range_begin, expected]
		if seen == 0:
			return "Objet %s : aucun noeud LOD1 ou LOD2 trouve." % asset["id"]
		print("TRACKSIDE lodMeters %s : %s m" % [asset["id"], str(lod)])
	return ""

func fail(message: String) -> void:
	push_error(message)
	quit(1)
