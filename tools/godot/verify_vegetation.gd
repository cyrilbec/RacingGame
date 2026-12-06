extends SceneTree

# Verifie les arbres 3D d'un circuit (Sebring par defaut, --stage <id> pour un autre) : VegetationField present, autant d'arbres que
# vegetation.json, aucune surface des materiaux remplaces visible, aucune couronne dans le couloir de l'axe (d - rayon < H).
# Affiche VEGETATION arbres=<n> lod0=<a> lod1=<b> lod2=<c> imp=<d> caches=<e>.

const Verify := preload("verify_vehicle.gd")

const DEFAULT_STAGE := "sebring"

func _initialize() -> void:
	call_deferred("verify")

# Bibliotheque commune (res://vegetation -> content/vegetation) : chaque essence des arbres est dans species.json,
# et chaque texture d'essence est importee avec mipmaps (sans quoi les arbres lointains scintillent).
func check_library(trees: Array) -> String:
	var registry = JSON.parse_string(FileAccess.get_file_as_string("res://vegetation/species.json"))
	if typeof(registry) != TYPE_DICTIONARY:
		return "res://vegetation/species.json est illisible."
	var known := {}
	for entry in registry["species"]:
		known[entry["id"]] = true
	for tree in trees:
		if not known.has(tree["species"]):
			return "Essence %s absente de species.json." % tree["species"]
	var used := {}
	for tree in trees:
		used[tree["species"]] = true
	for id in known:
		var folder := "res://vegetation/%s" % id
		if not DirAccess.dir_exists_absolute(folder):
			# Essence inscrite d'avance (prompt 16) : dossier absent tant qu'aucun arbre ne l'utilise.
			if used.has(id):
				return "Essence %s utilisée sans dossier %s." % [id, folder]
			continue
		for file in DirAccess.get_files_at(folder):
			if file.ends_with(".png.import") and FileAccess.get_file_as_string("%s/%s" % [folder, file]).contains("mipmaps/generate=false"):
				return "%s/%s : mipmaps/generate=false (lancer build-vegetation.ps1 ou passer a true)." % [folder, file]
	return ""

func verify() -> void:
	var args := OS.get_cmdline_user_args()
	var stage_id := DEFAULT_STAGE
	if args.size() == 4 and args[2] == "--stage":
		stage_id = args[3]
		args = args.slice(0, 2)
	var user_data := Verify.user_data_dir()
	if DisplayServer.get_name() != "headless" or args.size() != 2 or args[0] != "--vegetation" \
			or user_data != args[1].replace("\\", "/").simplify_path() or not user_data.contains("/vegetation/"):
		fail("Attendu : --headless --script verify_vegetation.gd -- --vegetation dossier_userdata_isolé [--stage identifiant]")
		return
	var data = JSON.parse_string(FileAccess.get_file_as_string("res://stages/%s/vegetation.json" % stage_id))
	if typeof(data) != TYPE_DICTIONARY:
		fail("vegetation.json est illisible.")
		return
	var library_error := check_library(data["trees"])
	if library_error != "":
		fail(library_error)
		return
	var error := Verify.start(root, {"session.stage": stage_id})
	if error != "":
		fail(error)
		return
	for i in 12:
		await process_frame
	var game := current_scene
	if game == null:
		fail("%s ne démarre pas." % stage_id)
		return
	var field := game.find_child("VegetationField", true, false)
	if field == null:
		fail("VegetationField absent du décor de %s." % stage_id)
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

	# Couloir : axe de route.json (ISO -> Godot : (-y, z, -x)), demi-largeur clearanceM de vegetation.json, sinon celle de stage.json.
	var route = JSON.parse_string(FileAccess.get_file_as_string("res://stages/%s/route.json" % stage_id))
	var stage = JSON.parse_string(FileAccess.get_file_as_string("res://stages/%s/stage.json" % stage_id))
	var half: float = float(data.get("clearanceM", stage["rubber"]["halfWidthMeters"]))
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
	var wind_error := check_wind(field)
	if wind_error != "":
		fail(wind_error)
		return
	print("PASS  Arbres 3D : %d arbres, %d noeuds MultiMesh, couloir dégagé." % [expected, stats["noeuds"]])
	quit(0)

# Vent (plan 63) : globales rg_wind / rg_wind_scroll declarees, uniformes `wind` et `height_m` poses sur les materiaux des arbres
# et des imposteurs (ils suivent WindTrees / WindImpostors), et effet coupe -> geometrie d'origine (bloc de vent sous `if (wind)`).
func check_wind(field: Node) -> String:
	var names := RenderingServer.global_shader_parameter_get_list()
	for id in ["rg_wind", "rg_wind_scroll"]:
		if not names.has(StringName(id)):
			return "Globale %s absente de [shader_globals]." % id
	var u: Dictionary = field.call("WindUniforms")
	print("INFO  vent : arbres=%d (vent %d) imposteurs=%d (vent %d) hauteurs=%d" % [u["arbres"], u["arbres_vent"], u["imposteurs"], u["imposteurs_vent"], u["hauteur_ok"]])
	if u["arbres"] == 0 or u["hauteur_ok"] != u["arbres"] + u["imposteurs"]:
		return "height_m manquant sur des materiaux d'arbres ou d'imposteurs."
	if u["arbres_vent"] != 0 and u["arbres_vent"] != u["arbres"]:
		return "wind pose sur une partie seulement des materiaux d'arbres."
	if u["imposteurs_vent"] != 0 and u["imposteurs_vent"] != u["imposteurs"]:
		return "wind pose sur une partie seulement des imposteurs."
	for path in ["res://Track/Vegetation.gdshader", "res://Track/VegetationImpostor.gdshader"]:
		var code := FileAccess.get_file_as_string(path)
		if not code.contains("Wind.gdshaderinc") or not code.contains("if (wind)"):
			return "%s : include Wind.gdshaderinc ou garde `if (wind)` absents." % path
		var body := code.substr(code.find("void vertex()"))
		if body.find("rgw_trunk") < body.find("if (wind)"):
			return "%s : le mouvement n'est pas sous la garde `if (wind)`." % path
	return ""

func fail(message: String) -> void:
	push_error(message)
	quit(1)
