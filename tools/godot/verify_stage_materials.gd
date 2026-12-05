extends SceneTree

# Verifie les shaders Assetto Corsa des circuits : AcMultilayer.gdshader se compile avec ses uniforms, et
# chaque stages/*/materials.json ne reference que des textures existantes et des parametres coherents.
# Les circuits dont le GLB a un panneau nomme comme de l'herbe (grass_ad_boards) sont demarres : le panneau ne doit
# pas passer au shader de sol en herbe, qui le rendrait strie et blanchi.

const Verify := preload("verify_vehicle.gd")
const GRASS_GROUND := "res://Track/GrassGround.gdshader"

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
	print("PASS  shaders AC : %d materiau(x) multicouches verifies, %d surface(s) de panneau hors herbe." % [checked, panels])
	quit(0)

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

func fail(message: String) -> void:
	push_error(message)
	print("FAIL  " + message)
	quit(1)
