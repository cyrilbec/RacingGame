extends SceneTree

# Verifie les arbres 3D de Sebring (plan 39, contrat-affichage.md) : VegetationField present, autant d'arbres que
# vegetation.json, aucune surface des materiaux remplaces visible, aucune couronne dans le couloir de l'axe (d - rayon < H).
# Affiche VEGETATION arbres=<n> lod0=<a> lod1=<b> lod2=<c> imp=<d> caches=<e>.

const STAGE := "sebring"

func _initialize() -> void:
	call_deferred("verify")

func verify() -> void:
	var args := OS.get_cmdline_user_args()
	var user_data := OS.get_user_data_dir().replace("\\", "/").simplify_path()
	if DisplayServer.get_name() != "headless" or args.size() != 2 or args[0] != "--vegetation" \
			or user_data != args[1].replace("\\", "/").simplify_path() or not user_data.contains("/vegetation/"):
		fail("Attendu : --headless --script verify_vegetation.gd -- --vegetation dossier_userdata_isolé")
		return
	var data = JSON.parse_string(FileAccess.get_file_as_string("res://stages/%s/vegetation.json" % STAGE))
	if typeof(data) != TYPE_DICTIONARY:
		fail("vegetation.json est illisible.")
		return
	var menu: Control = load("res://VehicleSelectionMenu.tscn").instantiate()
	if change_scene_to_node(menu) != OK:
		fail("Le sélecteur ne se charge pas.")
		return
	await scene_changed
	var stages := menu.get_node("%Stages") as OptionButton
	var index := -1
	for i in stages.item_count:
		if stages.get_item_text(i).contains("Sebring"):
			index = i
			break
	if index < 0:
		fail("Sebring est absent du sélecteur.")
		return
	stages.select(index)
	stages.item_selected.emit(index)
	menu.get_node("%StartButton").pressed.emit()
	for i in 12:
		await process_frame
	var game := current_scene
	if game == menu:
		fail("Sebring ne démarre pas.")
		return
	var field := game.find_child("VegetationField", true, false)
	if field == null:
		fail("VegetationField absent du décor de Sebring.")
		return
	var stats: Dictionary = field.call("Stats")
	var expected: int = (data["trees"] as Array).size()
	print("VEGETATION arbres=%d lod0=%d lod1=%d lod2=%d imp=%d caches=%d noeuds=%d" % [stats["arbres"], stats["lod0"], stats["lod1"], stats["lod2"], stats["imp"], stats["caches"], stats["noeuds"]])
	if stats["arbres"] != expected:
		fail("arbres=%d, vegetation.json en compte %d." % [stats["arbres"], expected])
		return
	if stats["lod0"] + stats["lod1"] + stats["lod2"] + stats["imp"] + stats["caches"] != expected:
		fail("Les niveaux ne couvrent pas tous les arbres.")
		return
	var visible: int = field.call("VisibleReplacedSurfaces", PackedStringArray(data["replacesMaterials"]))
	if visible > 0:
		fail("%d surface(s) des matériaux remplacés restent visibles." % visible)
		return

	# Couloir : axe de route.json (ISO -> Godot : (-y, z, -x)), demi-largeur de stage.json.
	var route = JSON.parse_string(FileAccess.get_file_as_string("res://stages/%s/route.json" % STAGE))
	var stage = JSON.parse_string(FileAccess.get_file_as_string("res://stages/%s/stage.json" % STAGE))
	var half: float = float(stage["rubber"]["halfWidthMeters"])
	var cells := {}
	for frame in route["frames"]:
		var c: Dictionary = frame["center"]
		var p := Vector2(-float(c["y"]), -float(c["x"]))
		var key := Vector2i(floori(p.x / 40.0), floori(p.y / 40.0))
		if not cells.has(key):
			cells[key] = PackedVector2Array()
		cells[key].append(p)
	var crowns: Array = field.call("Crowns")
	var worst := 1e9
	var inside := 0
	for crown in crowns:
		var at := Vector2(crown.x, crown.z)
		var key := Vector2i(floori(at.x / 40.0), floori(at.y / 40.0))
		var nearest := 1e9
		for dx in range(-1, 2):
			for dz in range(-1, 2):
				var list = cells.get(Vector2i(key.x + dx, key.y + dz))
				if list == null:
					continue
				for p in list:
					nearest = minf(nearest, at.distance_to(p))
		var clearance: float = nearest - crown.y - half
		worst = minf(worst, clearance)
		if clearance < 0.0:
			inside += 1
	print("INFO  couronnes dans le couloir : %d, dégagement minimal %.2f m" % [inside, worst])
	if inside > 0:
		fail("%d couronne(s) coupent le couloir de l'axe (pire : %.2f m)." % [inside, worst])
		return
	print("PASS  Arbres 3D : %d arbres, %d noeuds MultiMesh, couloir dégagé." % [expected, stats["noeuds"]])
	quit(0)

func fail(message: String) -> void:
	push_error(message)
	quit(1)
