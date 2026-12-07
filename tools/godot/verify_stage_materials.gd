extends SceneTree

# Verifie les shaders Assetto Corsa des circuits : AcMultilayer.gdshader se compile avec ses uniforms, et
# chaque stages/*/materials.json ne reference que des textures existantes et des parametres coherents.
# Les circuits dont le GLB a un panneau nomme comme de l'herbe (grass_ad_boards) sont demarres : le panneau ne doit
# pas passer au shader de sol en herbe, qui le rendrait strie et blanchi.
# Circuits a vibreurs cuits (road_materials.json) : aucune touffe d'herbe sous un vibreur, dont ses brins perceraient la face.
# Chaque circuit a herbe en brins : aucun pave d'herbe ne depasse MAX_CHUNK_WORK.

const Verify := preload("verify_vehicle.gd")
const GRASS_GROUND := "res://Track/GrassGround.gdshader"
const BLADE_HEIGHT_M := 0.10   # au plus haut : brins de 9 cm
const KERB_CHUNKS := 40        # paves de 6 m controles par circuit, repartis sur les vibreurs
const CHUNK_M := 6.0
# Herbe en brins : paires point x triangle examinees pour poser le pave le plus couteux d'un circuit (GrassBlades.ChunkWorkForVerification,
# compte sans chrono). Pire pave livre : 141 000 (Sebring) ; 500 000 vaut quelques ms. Le test de chaque point contre chaque vibreur
# voisin en donnait 40 millions a Sebring (plus d'une seconde par pave, figement en roulant).
const MAX_CHUNK_WORK := 500000

func _initialize() -> void:
	call_deferred("verify")

func verify() -> void:
	var args := OS.get_cmdline_user_args()
	var user_data := Verify.user_data_dir()
	if DisplayServer.get_name() != "headless" or args.size() != 2 or args[0] != "--stage-materials" \
			or user_data != args[1].replace("\\", "/").simplify_path() or not user_data.contains("/stage-materials-test/"):
		fail("Attendu : --headless --script verify_stage_materials.gd -- --stage-materials dossier_userdata_isolé")
		return
	var shader := load("res://Track/AcMultilayer.gdshader") as Shader
	if shader == null:
		fail("AcMultilayer.gdshader ne se charge pas.")
		return
	var uniforms := []
	for uniform in shader.get_shader_uniform_list():
		uniforms.append(uniform.name)
	for name in ["base_tex", "mask_tex", "layer_r", "layer_g", "layer_b", "layer_a", "detail_normal", "layer_enabled",
			"layer_tile", "use_base", "replace_base", "use_normal", "detail_mean", "roughness_base"]:
		if not uniforms.has(name):
			fail("Uniform absent du shader : %s." % name)
			return
	var checked := 0
	for stage in DirAccess.get_directories_at("res://stages"):
		var path := "res://stages/%s/materials.json" % stage
		if not FileAccess.file_exists(path):
			continue
		var data = JSON.parse_string(FileAccess.get_file_as_string(path))
		if typeof(data) != TYPE_DICTIONARY or not data.has("materials"):
			fail("%s est illisible." % path)
			return
		for name in data["materials"]:
			var entry: Dictionary = data["materials"][name]
			var files: Array = entry["layers"].duplicate()
			files.append(entry["mask"])
			for key in ["base", "normal"]:
				if entry.has(key):
					files.append(entry[key])
			for file in files:
				var texture = load("res://stages/%s/%s" % [stage, file])
				if not (texture is Texture2D):
					fail("%s : texture introuvable ou non importee (%s)." % [name, file])
					return
			if entry["layerEnabled"].size() != 4 or entry["layerTile"].size() != 4 or not (1.0 in entry["layerEnabled"]):
				fail("%s : couches incoherentes." % name)
				return
			var material := ShaderMaterial.new()
			material.shader = shader
			material.set_shader_parameter("layer_enabled", Vector4(1, 0, 0, 0))
			checked += 1
	var panels := 0
	for stage in DirAccess.get_directories_at("res://stages"):
		var names := grass_panel_materials(stage)
		if names.is_empty():
			continue
		await close_session()
		var error := Verify.start(root, {"session.stage": stage})
		if error != "":
			fail(error)
			return
		for i in 12:
			await process_frame
		if current_scene == null:
			fail("%s ne démarre pas." % stage)
			return
		var seen := 0
		var grass := 0
		for node in current_scene.find_children("*", "MeshInstance3D", true, false):
			var instance := node as MeshInstance3D
			if instance.mesh == null:
				continue
			for surface in instance.mesh.get_surface_count():
				var source := instance.mesh.surface_get_material(surface)
				if source == null:
					continue
				var override := instance.get_surface_override_material(surface) as ShaderMaterial
				var ground := override != null and override.shader != null and override.shader.resource_path == GRASS_GROUND
				if names.has(source.resource_name):
					seen += 1
					if ground:
						fail("%s : le panneau %s (%s) est rendu en herbe." % [stage, instance.name, source.resource_name])
						return
				elif ground:
					grass += 1
		if seen == 0 or grass == 0:
			fail("%s : panneaux vus %d, surfaces en herbe %d." % [stage, seen, grass])
			return
		panels += seen
	var failures := PackedStringArray()
	var kerb_chunks := 0
	for stage in DirAccess.get_directories_at("res://stages"):
		var kerbs := kerb_materials(stage)
		await close_session()
		var error := Verify.start(root, {"session.stage": stage})
		if error != "":
			fail(error)
			return
		for i in 12:
			await process_frame
		if current_scene == null:
			fail("%s ne démarre pas." % stage)
			return
		var blades := current_scene.find_child("GrassBlades", true, false)
		if blades != null:
			var started := Time.get_ticks_usec()
			var work: Dictionary = blades.call("ChunkWorkForVerification")
			print("HERBE %s cout paves=%d pire=%d a (%.0f ; %.0f)" % [stage, work["paves"], work["pire"], work["x"], work["z"]])
			print("~ HERBE %s cout calcule en %.0f ms" % [stage, (Time.get_ticks_usec() - started) / 1000.0])
			if work["pire"] > MAX_CHUNK_WORK:
				failures.append("%s : pave d'herbe a (%.0f ; %.0f) trop couteux, %d paires point x triangle (plafond %d)." % [
					stage, work["x"], work["z"], work["pire"], MAX_CHUNK_WORK])
		if kerbs.is_empty():
			continue
		var result := tufts_under_kerbs(current_scene, kerbs)
		print("HERBE %s paves=%d touffes=%d sous_vibreur=%d" % [stage, result.x, result.y, result.z])
		kerb_chunks += result.x
		if result.z > 0:
			failures.append("%s : %d touffe(s) d'herbe sous un vibreur." % [stage, result.z])
	if not failures.is_empty():
		fail(" ".join(failures))
		return
	for stage in DirAccess.get_directories_at("res://stages"):
		var look = JSON.parse_string(FileAccess.get_file_as_string("res://stages/%s/materials_look.json" % stage)) if FileAccess.file_exists("res://stages/%s/materials_look.json" % stage) else null
		# Familles actives dès Haut : calque de famille (coulures, murs) sous le préréglage Ultra.
		if typeof(look) != TYPE_DICTIONARY or not look.get("layers", []).any(func(l) -> bool: return l.get("kind") in ["Streaks", "WallBlocks"] and l.get("minQuality", "Low") != "Ultra"):
			continue
		await close_session()
		var error := Verify.start(root, {"session.stage": stage})
		if error != "":
			fail(error)
			return
		for i in 12:
			await process_frame
		var counts := {}
		var glass := 0
		var paint := 0
		var glass_rules: Array[RegEx] = []  # familles « vitrage » declarees par le circuit (materiaux hors nom WINDOWS, Daytona)
		for rule in look.get("families", []):
			if str(rule.get("family", "")) == "vitrage":
				var glass_rule := RegEx.new()
				glass_rule.compile(str(rule.get("match", "")))
				glass_rules.append(glass_rule)
		for node in current_scene.find_children("*", "MeshInstance3D", true, false):
			var instance := node as MeshInstance3D
			if instance.mesh == null:
				continue
			for surface in instance.mesh.get_surface_count():
				var override := instance.get_surface_override_material(surface) as ShaderMaterial
				if override != null and override.shader != null and override.shader.resource_path.begins_with("res://Track/TrackSurface"):
					var family: int = override.get_shader_parameter("family")
					counts[family] = int(counts.get(family, 0)) + 1
				var material := instance.mesh.surface_get_material(surface) as BaseMaterial3D
				if material != null and (material.resource_name.to_upper().contains("WINDOWS") or material.resource_name.to_upper().contains("TRANSGLASS") 						or glass_rules.any(func(rule: RegEx) -> bool: return rule.search(material.resource_name) != null)):
					if material.roughness <= 0.06:
						glass += 1
				if material != null and stage == "sebring" and material.resource_name.to_upper() in ["CARS_1", "PICKUPTRUCK_1", "RV_VANS_1", "TRAILER_VAN1", "TRUCK_TRAILERBACK_1", "WHEELS_1", "GOLFKART_1"]:
					if material.roughness < 0.5 and material.albedo_color.r > 1.5:
						paint += 1
		print("FAMILLES %s verif beton=%d metal=%d pneus=%d tole=%d toile=%d crepi=%d vitrage=%d vehicules=%d" % [stage, counts.get(0, 0), counts.get(1, 0), counts.get(2, 0), counts.get(4, 0), counts.get(5, 0), counts.get(6, 0), glass, paint])
		var declared := []
		for rule in look.get("families", []):
			declared.append(str(rule.get("family", "")))
		for family in [4, 5, 6]:
			# Une famille n'est exigee que si le circuit la declare (Road Atlanta : ni tole ni toile).
			if not declared.has(["tole", "toile", "crepi"][family - 4]) and family != 6:
				continue
			if int(counts.get(family, 0)) == 0 or glass == 0:
				fail("%s : famille %d ou vitrage absents (familles des Haut)." % [stage, family])
				return
		if stage == "sebring" and paint == 0:
			fail("sebring : materiaux vehicule non releves (famille vehicule).")
			return
	print("PASS  shaders AC : %d materiau(x) multicouches verifies, %d surface(s) de panneau hors herbe, %d pave(s) de vibreur sans herbe dessous." % [checked, panels, kerb_chunks])
	quit(0)

# Libere la partie precedente : ses reglages sont verrouilles tant qu'elle vit.
func close_session() -> void:
	if current_scene != null:
		current_scene.queue_free()
		current_scene = null
		for i in 12:
			await process_frame

# Materiaux du GLB dont le nom contient a la fois « grass » et un mot de panneau (JSON du GLB lu sans charger la scene).
func grass_panel_materials(stage: String) -> PackedStringArray:
	var found := PackedStringArray()
	var file := FileAccess.open("res://stages/%s/%s.glb" % [stage, stage], FileAccess.READ)
	if file == null:
		return found
	file.seek(12)
	var length := file.get_32()
	file.get_32()
	var gltf = JSON.parse_string(file.get_buffer(length).get_string_from_utf8())
	if typeof(gltf) != TYPE_DICTIONARY:
		return found
	var panel := RegEx.create_from_string("(?i)board|banner|sponsor")
	for material in gltf.get("materials", []):
		var name := String(material.get("name", ""))
		if name.to_lower().contains("grass") and panel.search(name) != null:
			found.append(name)
	return found

func kerb_materials(stage: String) -> PackedStringArray:
	var found := PackedStringArray()
	var path := "res://stages/%s/road_materials.json" % stage
	if not FileAccess.file_exists(path):
		return found
	var data = JSON.parse_string(FileAccess.get_file_as_string(path))
	if typeof(data) == TYPE_DICTIONARY:
		for entry in data.get("materials", []):
			if entry.get("kind", "") == "kerb":
				found.append(entry["name"])
	return found

# Vector3i(paves controles, touffes vues, touffes sous un vibreur). Geometrie des vibreurs relue sur la scene, pas sur GrassBlades.
func tufts_under_kerbs(scene: Node, kerbs: PackedStringArray) -> Vector3i:
	var blades := scene.find_child("GrassBlades", true, false) as Node3D
	if blades == null:
		return Vector3i.ZERO
	var to_blades := blades.global_transform.affine_inverse()
	var cells := {}   # pave -> triangles (3 sommets consecutifs) des vibreurs qui le touchent
	for node in scene.find_children("*", "MeshInstance3D", true, false):
		var instance := node as MeshInstance3D
		if instance.mesh == null or not instance.visible:
			continue
		for surface in instance.mesh.get_surface_count():
			var source := instance.mesh.surface_get_material(surface)
			if source == null or not kerbs.has(source.resource_name):
				continue
			var arrays := instance.mesh.surface_get_arrays(surface)
			var vertices: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
			var indices = arrays[Mesh.ARRAY_INDEX]
			var count: int = indices.size() if indices != null else vertices.size()
			var transform := to_blades * instance.global_transform
			for t in range(0, count - 2, 3):
				var corners: Array[Vector3] = []
				for c in 3:
					corners.append(transform * vertices[indices[t + c] if indices != null else t + c])
				var low_x := floori(minf(corners[0].x, minf(corners[1].x, corners[2].x)) / CHUNK_M)
				var high_x := floori(maxf(corners[0].x, maxf(corners[1].x, corners[2].x)) / CHUNK_M)
				var low_z := floori(minf(corners[0].z, minf(corners[1].z, corners[2].z)) / CHUNK_M)
				var high_z := floori(maxf(corners[0].z, maxf(corners[1].z, corners[2].z)) / CHUNK_M)
				for z in range(low_z, high_z + 1):
					for x in range(low_x, high_x + 1):
						var key := Vector2i(x, z)
						if not cells.has(key):
							cells[key] = []
						cells[key].append(corners)
	var keys := cells.keys()
	keys.sort()
	var checked := mini(KERB_CHUNKS, keys.size())
	var seen := 0
	var under := 0
	for i in checked:
		var key: Vector2i = keys[i * keys.size() / checked]
		var tufts: PackedVector3Array = blades.call("TuftsForVerification", (Vector2(key) + Vector2(0.5, 0.5)) * CHUNK_M)
		seen += tufts.size()
		for p in tufts:
			for corners in cells[key]:
				var y := height_in(corners, p)
				if y - p.y > -0.005 and y - p.y < BLADE_HEIGHT_M:
					under += 1
					break
	return Vector3i(checked, seen, under)

# Hauteur du triangle a la verticale de p ; -INF hors du triangle.
func height_in(c: Array, p: Vector3) -> float:
	var a: Vector3 = c[0]
	var b: Vector3 = c[1]
	var d: Vector3 = c[2]
	var det := (b.z - d.z) * (a.x - d.x) + (d.x - b.x) * (a.z - d.z)
	if absf(det) < 1e-6:
		return -INF
	var u := ((b.z - d.z) * (p.x - d.x) + (d.x - b.x) * (p.z - d.z)) / det
	var v := ((d.z - a.z) * (p.x - d.x) + (a.x - d.x) * (p.z - d.z)) / det
	if u < 0.0 or v < 0.0 or u + v > 1.0:
		return -INF
	return u * a.y + v * b.y + (1.0 - u - v) * d.y

func fail(message: String) -> void:
	push_error(message)
	print("FAIL  " + message)
	quit(1)
