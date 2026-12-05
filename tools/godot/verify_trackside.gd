extends SceneTree

# Verifie les objets de bord de piste d'un circuit (Sebring par defaut, --stage <id> pour un autre) : TracksideField present,
# autant d'instances que trackside.json, chaque objet a son fichier dans la bibliotheque, aucun noeud MultiMesh sans maillage.
# Affiche TRACKSIDE instances=<n> noeuds=<m>.

const Verify := preload("verify_vehicle.gd")

const DEFAULT_STAGE := "sebring"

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
	var files := {}
	for asset in library["assets"]:
		files[asset["id"]] = asset["file"]
	for instance in data["instances"]:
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
	var expected: int = (data["instances"] as Array).size()
	print("TRACKSIDE instances=%d noeuds=%d" % [stats["instances"], stats["noeuds"]])
	if stats["instances"] != expected:
		fail("instances=%d, trackside.json en compte %d." % [stats["instances"], expected])
		return
	var total := 0
	for node in field.get_children():
		var multimesh: MultiMesh = (node as MultiMeshInstance3D).multimesh if node is MultiMeshInstance3D else null
		if multimesh == null or multimesh.mesh == null:
			fail("Noeud %s sans maillage." % node.name)
			return
		if node.name.ends_with("_LOD0"):
			total += multimesh.instance_count
	if total != expected:
		fail("Les noeuds LOD0 portent %d instances, trackside.json en compte %d." % [total, expected])
		return
	var error_pile := check_piles(field, data["instances"])
	if error_pile != "":
		fail(error_pile)
		return
	print("TRACKSIDE colonnes=%d pneusPile=%d" % [stats["colonnes"], stats["pneusPile"]])
	print("PASS  Objets de bord de piste : %d instances, %d noeuds MultiMesh." % [expected, stats["noeuds"]])
	quit(0)

# Chaque pneu de pile (au moins 2 pneus a 0,15 m en x, z) doit etre couvert par une colonne tyre_stack (x, z a 0,15 m, y dans la hauteur).
func check_piles(field: Node, instances: Array) -> String:
	var columns: Array = field.call("Columns")
	var tyres: Array = []
	var grid := {}
	for item in instances:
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

func fail(message: String) -> void:
	push_error(message)
	quit(1)
